using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using NAudio.CoreAudioApi;
using SideMic;

class Checks {
    static void Check(bool ok, string label) {
        if (!ok) throw new Exception("FAIL " + label);
        Console.WriteLine("OK " + label);
    }
    class Signal : ISampleProvider {
        public WaveFormat WaveFormat { get { return WaveFormat.CreateIeeeFloatWaveFormat(48000,1); } }
        public int Read(float[] x,int offset,int count) {
            for (int i=0; i<count; i++) x[i+offset] = .125f;
            return count;
        }
    }
    static void CapturePanel(Window view) {
        var panel = (Grid)view.FindName("Panel");
        panel.Measure(new Size(848,645));
        panel.Arrange(new Rect(0,0,848,645));
        panel.UpdateLayout();
        var image = new RenderTargetBitmap(848,645,96,96,PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc=visual.RenderOpen()) {
            dc.DrawRectangle(view.Background,null,new Rect(0,0,848,645));
            dc.DrawRectangle(new VisualBrush(panel),null,new Rect(28,19,792,610));
        }
        image.Render(visual);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(image));
        using (var f=File.Create("build/panel.png")) enc.Save(f);
    }
    static void PipeCheck() {
        string heard = null;
        var say = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "say.exe");
        var ui = Dispatcher.CurrentDispatcher;
        using (var agent = new Agent(ui, s=>{ heard=s; return "Accepted"; })) {
            var process = Process.Start(new ProcessStartInfo(say, "Signal check") {
                UseShellExecute=false, CreateNoWindow=true });
            var watch = Stopwatch.StartNew();
            while (!process.HasExited && watch.ElapsedMilliseconds < 6000) {
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(()=>{}));
                Thread.Sleep(10);
            }
            Check(process.HasExited && process.ExitCode == 0 && heard=="Signal check","agent accepts one local line");
        }
        var off = Process.Start(new ProcessStartInfo(say,"Test") {UseShellExecute=false,CreateNoWindow=true});
        Check(off.WaitForExit(5000) && off.ExitCode==1,"disabled agent fails closed");
    }

    [STAThread]
    static void Main(string[] args) {
        var demo = Speech.Demo();
        Check(demo.Length > 8*48000 && demo.Length < 10*48000, "packaged performance");
        var voice = Speech.Speak("Test.", null, true);
        Check(voice.Length>1000 && voice.Max(x=>Math.Abs(x)) <= .10001f,"offline TTS and limiter");
        var phones = new Bus(null);
        var mix = new Bus(new Signal());
        float[] data = new float[48000];
        phones.Cue(demo);
        mix.Read(data,0,data.Length);
        Check(data.All(x=>x==.125f),"preview stays off cable and microphone passes unchanged");
        phones.Read(data,0,data.Length);
        Check(data.Max(x=>Math.Abs(x))<=.04001f && data.Any(x=>x!=0),"preview capped at 40% of 0.1");
        phones.Stop();
        phones.Read(data,0,data.Length);
        Check(data.All(x=>x==0),"headphones receive no microphone audio");
        mix.Cue(Enumerable.Repeat(.1f,48000).ToArray());
        mix.Read(data,0,data.Length);
        Check(data.Last()>.135 && data.Last()<.139,"ducking and mic preserved");
        Check(!mix.Busy,"cue ends once");
        mix.Cue(demo); mix.Stop();
        Check(!mix.Busy,"stop clears playback");
        var app = new App();
        var w=app.Window;
        Check(!((Button)w.FindName("Send")).IsEnabled && !((CheckBox)w.FindName("Agent")).IsEnabled &&
            ((CheckBox)w.FindName("Monitor")).IsChecked==false, "safe initial state");
        CapturePanel(w);
        PipeCheck();
        if (args.Contains("--idle-cable-test")) {
            var source = (MMDevice)((ComboBox)w.FindName("Mic")).SelectedItem;
            var cable = (MMDevice)((ComboBox)w.FindName("Cable")).SelectedItem;
            Check(source!=null && cable!=null && cable.FriendlyName.StartsWith("CABLE Input"),"matched cable");
            using(var route = new Route(source, cable)) {
                Thread.Sleep(1200);
                Check(!route.Failed,"WASAPI microphone relay");
            }
            using (var route = new Route(null,cable)) {
                route.Mixer.Cue(demo);
                Thread.Sleep(950);
                Check(!route.Failed && route.Mixer.VoicePeak>0,"WASAPI cue output on idle cable");
            }
        }
        w.Close();
    }
}
