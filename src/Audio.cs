using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Speech.Synthesis;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace SideMic {
    static class Speech {
        public const int Rate = 48000;
        public const int MaxChars = 240;

        public static float[] Demo() {
            return Decode(Assembly.GetExecutingAssembly().GetManifestResourceStream("demo.wav"));
        }

        public static float[] ReadFile(string path) {
            return Decode(File.OpenRead(path));
        }

        public static float[] Speak(string text, string voice, bool effect) {
            if (string.IsNullOrWhiteSpace(text) || text.Length > MaxChars)
                throw new ArgumentException("Use a line of 1–240 characters.");
            using (var synth = new SpeechSynthesizer())
            using (var wav = new MemoryStream()) {
                if (!string.IsNullOrEmpty(voice)) synth.SelectVoice(voice);
                synth.Rate = effect ? -2 : 0;
                synth.SetOutputToWaveStream(wav);
                synth.Speak(text);
                synth.SetOutputToNull();
                wav.Position = 0;
                float[] samples = Decode(wav);
                if (effect) {
                    // Lower pitch a little and add a quiet metallic double.
                    var fx = new float[(int)(samples.Length / .91)];
                    for (int i = 0; i < fx.Length; i++) {
                        int p = (int)(i * .91);
                        double x = samples[p] * (1 + .14 * Math.Sin(2 * Math.PI * 39 * i / Rate));
                        if (p >= 811) x += samples[p - 811] * .21;
                        if (p >= 1901) x -= samples[p - 1901] * .09;
                        fx[i] = (float)x;
                    }
                    return Limit(fx);
                }
                return samples;
            }
        }

        public static ISampleProvider Mono(ISampleProvider input) {
            if (input.WaveFormat.Channels == 2) input = new StereoToMonoSampleProvider(input);
            if (input.WaveFormat.Channels != 1) throw new ArgumentException("Select a mono or stereo source.");
            if (input.WaveFormat.SampleRate != Rate) input = new WdlResamplingSampleProvider(input, Rate);
            return input;
        }

        static float[] Decode(Stream stream) {
            using (stream)
            using (var file = new WaveFileReader(stream)) {
                if (file.TotalTime.TotalSeconds > 30) throw new ArgumentException("Choose a WAV up to 30 seconds long.");
                var mono = Mono(file.ToSampleProvider());
                var data = new List<float>();
                var chunk = new float[4096];
                int read;
                while ((read = mono.Read(chunk, 0, chunk.Length)) > 0) {
                    for (int i = 0; i < read; i++) data.Add(chunk[i]);
                    if (data.Count > Rate * 30) throw new ArgumentException("Choose a shorter WAV.");
                }
                return Limit(data.ToArray());
            }
        }

        public static float[] Limit(float[] data) {
            float peak = 0;
            foreach (var x in data) peak = Math.Max(peak, Math.Abs(x));
            if (peak == 0 || float.IsInfinity(peak) || float.IsNaN(peak))
                throw new ArgumentException("This clip has no usable audio.");
            // Peak at most -20 dBFS at full level, -28 dBFS at the 40% default.
            float gain = Math.Min(1f, .1f / peak);
            for (int i = 0; i < data.Length; i++) data[i] *= gain;
            return data;
        }
    }

    // Only the original mic and the active cue enter the cable. The monitor has
    // its own playback cursor and never receives microphone samples.
    class Bus : ISampleProvider {
        readonly ISampleProvider mic;
        readonly object gate = new object();
        float[] clip;
        int cursor;
        float duck = 1;
        public volatile float Gain = .4f;
        public volatile float VoicePeak, MicPeak;
        public bool Busy { get { lock (gate) return clip != null; } }
        public WaveFormat WaveFormat { get; private set; }
        public Bus(ISampleProvider input) {
            mic = input;
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(Speech.Rate, 1);
        }
        public void Cue(float[] audio) { lock (gate) { clip = audio; cursor = 0; } }
        public void Stop() { Cue(null); }
        public int Read(float[] buffer, int offset, int count) {
            int n = mic == null ? 0 : mic.Read(buffer, offset, count);
            Array.Clear(buffer, offset+n, count-n);
            float micPeak = 0, voicePeak = 0;
            lock (gate) {
                for (int j = 0; j < count; j += 480) {
                    int end = Math.Min(j+480, count);
                    double sum = 0;
                    for (int i = j; i < end; i++) {
                        float x = buffer[offset+i];
                        micPeak = Math.Max(micPeak, Math.Abs(x));
                        sum += x*x;
                    }
                    duck += sum > (end-j)*.013*.013 ? (.3f-duck)*.24f : (1-duck)*.036f;
                    for (int i = j; i < end && clip != null; i++) {
                        float v = clip[cursor++] * Gain * duck;
                        voicePeak = Math.Max(voicePeak, Math.Abs(v));
                        buffer[offset+i] = Math.Max(-1f, Math.Min(1f, buffer[offset+i]+v));
                        if (cursor == clip.Length) clip = null;
                    }
                }
            }
            MicPeak = micPeak;
            VoicePeak = voicePeak;
            return count;
        }
    }

    sealed class Route : IDisposable {
        WasapiCapture capture;
        WasapiOut output;
        public Bus Mixer;
        public volatile bool Failed;
        volatile bool closing;

        public Route(MMDevice input, MMDevice dest) {
            try {
                ISampleProvider source = null;
                if (input != null) {
                    capture = new WasapiCapture(input, true, 30);
                    // Shared-mode conversion keeps multichannel interfaces usable.
                    capture.WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(Speech.Rate, 1);
                    var buffer = new BufferedWaveProvider(capture.WaveFormat) {
                        BufferDuration = TimeSpan.FromMilliseconds(120), DiscardOnBufferOverflow = true
                    };
                    capture.DataAvailable += (s,e) => buffer.AddSamples(e.Buffer, 0, e.BytesRecorded);
                    capture.RecordingStopped += (s,e) => { if (!closing) Failed = true; };
                    source = buffer.ToSampleProvider();
                    capture.StartRecording();
                }
                Mixer = new Bus(source);
                output = new WasapiOut(dest, AudioClientShareMode.Shared, true, 45);
                output.PlaybackStopped += (s,e) => { if (!closing) Failed = true; };
                output.Init(new MonoToStereoSampleProvider(Mixer).ToWaveProvider());
                output.Play();
            } catch { Dispose(); throw; }
        }
        public void Dispose() {
            closing = true;
            if (Mixer != null) Mixer.Stop();
            try { if (capture != null) capture.Dispose(); }
            finally { if (output != null) output.Dispose(); }
        }
    }
}
