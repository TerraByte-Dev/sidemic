using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using NAudio.CoreAudioApi;

namespace SideMic {
    class App {
        public readonly Window Window;
        readonly MMDeviceEnumerator devices = new MMDeviceEnumerator();
        readonly ComboBox mic, cable, phones, voices;
        readonly CheckBox agent, monitor, effect;
        readonly Slider level;
        readonly TextBox line;
        readonly DispatcherTimer timer = new DispatcherTimer();
        Route live, local;
        Agent endpoint;
        float[] loaded;
        string clipName;
        int generation;
        bool rendering, lastPreview;
        float inMeter, outMeter;
        readonly System.Diagnostics.Stopwatch idle = new System.Diagnostics.Stopwatch();

        T Get<T>(string name) where T : class { return Window.FindName(name) as T; }
        Button Btn(string name) { return Get<Button>(name); }
        TextBlock Label(string name) { return Get<TextBlock>(name); }
        void Log(string msg) { Label("Message").Text = msg; }
        static SolidColorBrush ColorOf(string hex) { return (SolidColorBrush)new BrushConverter().ConvertFromString(hex); }
        static bool On(CheckBox box) { return box.IsChecked == true; }
        static bool Virtual(MMDevice d) {
            return Regex.IsMatch(d.FriendlyName, @"cable|voicemeeter|virtual|blackhole|loopback|stereo mix|steam streaming", RegexOptions.IgnoreCase);
        }

        public App() {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
                Window = (Window)XamlReader.Load(stream);
            mic = Get<ComboBox>("Mic"); cable = Get<ComboBox>("Cable");
            phones = Get<ComboBox>("Phones"); voices = Get<ComboBox>("Voices");
            agent = Get<CheckBox>("Agent"); monitor = Get<CheckBox>("Monitor");
            effect = Get<CheckBox>("Effect"); level = Get<Slider>("Level");
            line = Get<TextBox>("Line");
            foreach (var key in new[]{"MicBars","VoiceBars"}) {
                var bars = Get<UniformGrid>(key);
                for (int j=0; j<42; j++) bars.Children.Add(new Rectangle {
                    RadiusX=1.5, RadiusY=1.5, Margin=new Thickness(1,0,1,0),
                    Fill=ColorOf(key=="MicBars" ? "#96E5B5" : "#FF885B"), Opacity=.14
                });
            }
            try {
                using (var s = new SpeechSynthesizer())
                    foreach (var v in s.GetInstalledVoices().Where(x=>x.Enabled))
                        voices.Items.Add(v.VoiceInfo.Name);
                voices.SelectedIndex = 0;
            } catch { Log("No Windows voice found. The demo and WAV playback are available."); }
            line.TextChanged += (s,e) => {
                loaded = null;
                clipName = null;
                DescribeClip();
            };
            Btn("Demo").Click += (s,e) => SelectDemo();
            Btn("Load").Click += (s,e) => {
                var dlg = new OpenFileDialog {Filter = "Wave audio (*.wav)|*.wav"};
                if (dlg.ShowDialog(Window) != true) return;
                try {
                    var samples = Speech.ReadFile(dlg.FileName);
                    line.Clear();
                    loaded = samples; clipName = dlg.SafeFileName; DescribeClip();
                } catch (Exception ex) { Log(ex.Message); }
            };
            Btn("Refresh").Click += (s,e) => Refresh();
            Btn("Start").Click += (s,e) => ToggleMix();
            Btn("Stop").Click += (s,e) => StopVoice();
            Btn("Preview").Click += (s,e) => Play(false, null);
            Btn("Send").Click += (s,e) => Play(true, null);
            level.ValueChanged += (s,e) => SetLevels();
            phones.SelectionChanged += (s,e) => CloseLocal();
            monitor.Unchecked += (s,e) => CloseLocal();
            agent.Checked += (s,e) => {
                try {
                    endpoint = new Agent(Window.Dispatcher, Submit);
                    Log("Agent access on. Only use this with local apps you trust.");
                } catch (Exception ex) { agent.IsChecked = false; Log(ex.Message); }
            };
            agent.Unchecked += (s,e) => {
                if (endpoint != null) { endpoint.Dispose(); endpoint = null; }
                StopVoice();
            };
            Window.PreviewKeyDown += (s,e) => { if (e.Key == Key.Escape) StopVoice(); };
            Window.Closed += (s,e) => { timer.Stop(); EndMix(); devices.Dispose(); };
            SelectDemo();
            Refresh();
            timer.Interval = TimeSpan.FromMilliseconds(45);
            timer.Tick += (s,e) => Tick();
            timer.Start();
        }

        void SelectDemo() {
            line.Clear(); loaded = Speech.Demo(); clipName = "Voice test"; DescribeClip();
        }
        void DescribeClip() {
            Label("Placeholder").Visibility = line.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
            Label("Clip").Text = loaded == null ? line.Text.Length + " / 240 characters" :
                string.Format("{0}   ·   {1:0.0} s   ·   Type to replace", clipName, loaded.Length / 48000.0);
        }
        void Refresh() {
            CloseLocal();
            try {
                var outputs = devices.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active).ToList();
                var inputs = devices.EnumerateAudioEndPoints(DataFlow.Capture,DeviceState.Active).Where(d=>!Virtual(d));
                Bind(mic, inputs, DataFlow.Capture);
                Bind(phones, outputs.Where(d=>!Virtual(d)), DataFlow.Render);
                var cables = outputs.Where(d=>Regex.IsMatch(d.FriendlyName,@"^CABLE( [-A-D]+)? Input\b",RegexOptions.IgnoreCase))
                    .OrderByDescending(d=>d.FriendlyName.StartsWith("CABLE Input",StringComparison.OrdinalIgnoreCase)).ToList();
                cable.DisplayMemberPath = "FriendlyName";
                cable.ItemsSource = cables; cable.SelectedIndex = 0;
                Btn("Start").IsEnabled = mic.SelectedItem != null && cable.SelectedItem != null;
                Label("Hint").Text = cables.Count > 0 ? "In your call app, select the matching CABLE Output as your mic." :
                    "Install VB-CABLE from vb-audio.com/Cable, reboot, then refresh.";
                if (!Btn("Start").IsEnabled) Log("Preview still works without a virtual cable. Connect a microphone and VB-CABLE for a live mix.");
            } catch (Exception ex) { Log(ex.Message); }
        }
        void Bind(ComboBox box, System.Collections.Generic.IEnumerable<MMDevice> list, DataFlow flow) {
            string id = "";
            try { using (var d = devices.GetDefaultAudioEndpoint(flow, Role.Multimedia)) id = d.ID; } catch { }
            box.DisplayMemberPath = "FriendlyName";
            box.ItemsSource = list.OrderByDescending(d=>d.ID==id).ToList();
            box.SelectedIndex = 0;
        }
        void ToggleMix() {
            if (live != null) { EndMix(); return; }
            StopVoice();
            try {
                live = new Route((MMDevice)mic.SelectedItem, (MMDevice)cable.SelectedItem);
                SetLevels();
                mic.IsEnabled = cable.IsEnabled = Btn("Refresh").IsEnabled = false;
                agent.IsEnabled = Btn("Send").IsEnabled = true;
                Btn("Start").Content = "End mix";
                Label("Status").Text = "Mix live";
                Label("Mode").Text = "Mic → virtual cable";
                Get<System.Windows.Shapes.Ellipse>("Dot").Fill = ColorOf("#96E5B5");
                Log("Live on the virtual cable. Select CABLE Output in your call app. Switch back before ending the mix.");
            } catch (Exception ex) { EndMix(); Log("Could not start the mix. " + ex.Message); }
        }
        void EndMix() {
            agent.IsChecked = false;
            StopVoice();
            if (live != null) { live.Dispose(); live = null; }
            agent.IsEnabled = Btn("Send").IsEnabled = false;
            mic.IsEnabled = cable.IsEnabled = Btn("Refresh").IsEnabled = true;
            Btn("Start").Content = "Start mix";
            Label("Status").Text = "Mix off";
            Label("Mode").Text = "Mic disconnected";
            Get<System.Windows.Shapes.Ellipse>("Dot").Fill = ColorOf("#FFC982");
            Log("Mix off. Use your original mic in your call app.");
        }
        void SetLevels() {
            float gain = (float)level.Value / 100;
            Label("Volume").Text = level.Value + "%";
            if (live != null) live.Mixer.Gain = gain;
            if (local != null) local.Mixer.Gain = gain;
        }
        void CloseLocal() {
            if (local != null) { local.Dispose(); local = null; }
        }
        void StopVoice() {
            generation++; rendering = false;
            if (live != null) live.Mixer.Stop();
            CloseLocal();
            Log("Voice stopped.");
        }
        bool Busy {
            get { return rendering || (live != null && live.Mixer.Busy) || (local != null && local.Mixer.Busy); }
        }
        string Submit(string text) {
            if (!On(agent) || live == null || live.Failed) return "Agent access off";
            if (Busy) return "Busy. Wait until the current line ends.";
            if (string.IsNullOrWhiteSpace(text) || text.Length > Speech.MaxChars) return "Invalid text";
            if (voices.SelectedItem == null) return "No installed voice";
            if (level.Value == 0) return "Voice muted";
            Play(true, text);
            return "Accepted";
        }
        async void Play(bool send, string request) {
            if (Busy) { Log("A voice is already playing. Press Esc to interrupt."); return; }
            if (send && live == null) { Log("Start the mix first."); return; }
            bool listen = !send || On(monitor);
            if (listen && phones.SelectedItem == null) { Log("Select headphones for local audio."); return; }
            int id = ++generation;
            rendering = true;
            try {
                float[] audio = request == null ? loaded : null;
                string text = request ?? line.Text;
                string name = voices.SelectedItem as string;
                bool robot = On(effect);
                if (audio == null) {
                    if (name == null) throw new InvalidOperationException("Install a Windows desktop voice or choose a WAV.");
                    Log("Generating speech locally…");
                    audio = await Task.Run(()=>Speech.Speak(text, name, robot));
                }
                if (generation != id) return;
                if (listen && (!send || On(monitor))) {
                    if (local == null) local = new Route(null,(MMDevice)phones.SelectedItem);
                    SetLevels();
                    local.Mixer.Cue(audio);
                }
                if (send) live.Mixer.Cue(audio);
                lastPreview = !send;
                Log(request != null ? "Agent speaking   ·   " + text :
                    (send ? "Speaking into the virtual cable." : "Previewing in headphones only."));
            } catch (Exception ex) { if (generation == id) Log(ex.Message); }
            finally { if (generation == id) rendering = false; }
        }
        void Meter(string key, float value, ref float prior) {
            prior = Math.Max(value, prior*.83f);
            double db = 20*Math.Log10(Math.Max(.000001,prior));
            var bars = Get<UniformGrid>(key+"Bars");
            int count = (int)Math.Ceiling((db+60)*bars.Children.Count/60);
            for (int i=0; i<bars.Children.Count; i++) bars.Children[i].Opacity = i<count ? 1 : .14;
            Label(key+"Db").Text = db < -60 ? "— dB" : db.ToString("0")+" dB";
        }
        bool wasPlaying;
        void Tick() {
            if (live != null && live.Failed) { EndMix(); Log("Audio device lost. Restore your call mic and refresh."); }
            if (local != null && local.Failed) { CloseLocal(); Log("Headphones disconnected."); }
            bool busy = Busy;
            if (busy) idle.Restart();
            if (wasPlaying && !busy && Label("Message").Text.StartsWith(lastPreview ? "Previewing" : "Speak"))
                Log(lastPreview ? "Preview complete." : "Voice finished. Microphone still live.");
            if (wasPlaying && !busy && Label("Message").Text.StartsWith("Agent speaking")) Log("Agent finished.");
            wasPlaying = busy;
            if (local != null && !busy && idle.ElapsedMilliseconds > 500) CloseLocal();
            Meter("Mic",live == null ? 0 : live.Mixer.MicPeak, ref inMeter);
            var bus = lastPreview ? local : live;
            Meter("Voice",bus == null ? 0 : bus.Mixer.VoicePeak, ref outMeter);
        }

        [STAThread]
        static void Main() {
            bool first;
            using (var mutex = new Mutex(true, "Local\\SideMic.Desktop", out first)) {
                if (!first) { MessageBox.Show("SideMic is already running."); return; }
                try { var app = new Application(); app.Run(new App().Window); }
                catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message, "SideMic"); }
            }
        }
    }
}
