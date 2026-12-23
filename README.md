<!-- Hero: CRT wordmark — see docs/assets/README.md for the image-gen prompt. -->
<p align="center">
  <img src="docs/assets/sidemic-wordmark.png" alt="SideMic" width="680" />
</p>

<p align="center">
  <strong>Give your AI a voice in your call.</strong><br/>
  A local Windows mixer that puts a second voice on your microphone, for calls, voice chat and streams.
</p>

<p align="center">
  <a href="LICENSE"><img alt="License: MIT" src="https://img.shields.io/badge/License-MIT-FF6037.svg"></a>
  <a href="https://github.com/TerraByte-Dev/sidemic/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/TerraByte-Dev/sidemic?color=FF6037&label=release"></a>
  <img alt="Windows x64" src="https://img.shields.io/badge/Windows-x64-FF6037">
  <img alt="No API key" src="https://img.shields.io/badge/no%20API%20key%20%C2%B7%20no%20GPU-FF6037">
  <img alt="C#, WPF, NAudio" src="https://img.shields.io/badge/C%23%20%C2%B7%20WPF%20%C2%B7%20NAudio-FF6037">
</p>

<p align="center">
  <a href="#get-started">Get started</a> ·
  <a href="#connect-a-call">Connect a call</a> ·
  <a href="#let-your-agent-talk">Let your agent talk</a> ·
  <a href="#sound-and-compatibility">Compatibility</a> ·
  <a href="#build-from-source">Build</a> ·
  <a href="https://discord.gg/MXBYHMpWk8">Discord</a>
</p>

<p align="center">
  <sub>brought to you by</sub><br/>
  <a href="https://github.com/TerraByte-Dev"><img src="docs/assets/terrabyte-logo.png" alt="TerraByte Solutions LLC" width="84" /></a>
</p>

---

Talk normally while your coding agent speaks, type a line yourself, or play a WAV. SideMic mixes both voices into one
virtual microphone on Windows. **When you talk, the second voice gets quieter.** Everything runs on your PC: no
server, no bot token, no subscription.

<p align="center">
  <img src="docs/assets/screenshots/sidemic-panel.png" alt="SideMic with separate microphone and voice meters, headphone monitoring and a voice level slider" width="100%" />
  <br/><sub><b>The mixer</b> — mic and voice meters, routing on the left, the second voice on the right. Rendered by the app's own check, mix off</sub>
</p>

## Get started

**[Download SideMic for Windows x64](https://github.com/TerraByte-Dev/sidemic/releases/latest/download/SideMic-Windows-x64.zip)** · [Hear the 9-second demo](https://github.com/TerraByte-Dev/sidemic/raw/refs/heads/main/assets/voice-test.wav) · [Setup guide for agents](CLAUDE.md)

1. Extract the entire release ZIP and open **SideMic.exe**.
2. Put headphones on, choose them under **Headphones for preview**, and click **Preview**.

That works before installing a virtual cable. Or let your coding agent do it. Paste this into it:

```text
Set up https://github.com/TerraByte-Dev/sidemic on this Windows PC. Follow AGENTS.md. Get me to headphone preview and show me how to let you speak.
```

Use a local agent that can download files and run commands on your PC.

## Connect a call

1. Install [VB-CABLE from VB-Audio](https://vb-audio.com/Cable/) if missing. Extract the driver package, run its setup as administrator and restart Windows. The driver is distributed separately. Check its terms for your use.
2. Choose your **real microphone**, **CABLE Input** and **headphones** in SideMic. Check **Hear the voice during calls** if you want to hear the second voice too. This never feeds your mic back into your headphones.
3. Click **Start mix**. In your voice app, change its microphone to **CABLE Output**. Leave its speakers on your headphones. The cable names describe opposite ends of the same connection.
4. Type a line, choose **Demo**, or **Load WAV**. Click **Speak live**. Use **Esc** to interrupt the voice. Your mic keeps working.
5. When finished, switch the voice app back to your real mic **before** clicking **End mix** or closing SideMic.

> [!IMPORTANT]
> Use a dedicated cable. Every app listening to that cable can hear the live mix. A physical mic mute silences your
> mic alone. Mute in the call app to silence both. Use headphones to prevent acoustic feedback. Let people know when
> you use generated speech.

## Let your agent talk

Turn on **Agent access** while the mix is live. From the extracted folder your agent can send a short line with the included command.

```powershell
.\say.exe "Voice test complete."
```

Agent access starts off and resets when you end the mix. It permits **any local program running under your Windows account** to submit text through a named pipe. Only enable it when you trust the programs running on your PC. There is no web server or bot token. SideMic doesn't listen to the other participants, record your mic or generate replies. You or your agent supply the words.

The sender accepts one line up to 240 characters. Exit code 0 means accepted for local synthesis. A busy or disconnected mixer returns 1, and invalid input returns 2. SideMic never queues up missed lines.

## Sound and compatibility

- **Demo** uses a pre-rendered neural performance. Live text uses an installed Windows desktop speech voice with an optional robotic effect. For a different TTS engine, generate a mono or stereo PCM WAV up to 30 seconds long and use **Load WAV**.
- **Voice level** starts at 40% with a peak ceiling near −28 dBFS. It changes only the added voice. Call apps may boost or suppress speech. Check their input meter or private test before speaking live.
- **Windows x64**, .NET Framework 4.8 and a standard VB-CABLE endpoint. No Python, GPU, subscription or API key required. This release is unsigned.
- Choose **CABLE Output** wherever you normally select a mic, such as Discord, a meeting app, OBS or a game. The app must support virtual microphones. Compatibility varies by app.
- No cable listed? Restart Windows after the driver install, use the standard cable device names and click **Refresh**. If the audio device disconnects, switch your call back to the real mic first.

Still silent? [Ask in the Discord](https://discord.gg/MXBYHMpWk8).

## Architecture

One small WPF app, a command-line sender and a set of checks, compiled with the C# compiler that ships with Windows.

- `src/Audio.cs` — the mixer, ducking, the voice limiter and the WASAPI device routes. Headphone output never gets the microphone.
- `src/App.cs` and `src/Main.xaml` — the window. Live routing and agent access start disabled.
- `src/Agent.cs` and `cli/Say.cs` — the opt-in local named pipe, restricted to your Windows account, one short line at a time.
- `tests/Checks.cs` — in-memory audio, Windows TTS, UI layout and the pipe, without sending sound to a device.

## Build from source

From the repository root in Windows PowerShell:

```powershell
.\build.ps1 -Test
.\dist\SideMic.exe
```

The script uses the Windows .NET Framework C# compiler, verifies two pinned NAudio packages from NuGet, and writes to `dist`. The standard checks exercise in-memory audio, Windows TTS, UI layout and local IPC without sending sound to a device. Run them with any live SideMic session closed. Maintainer notes are in [CLAUDE.md](CLAUDE.md#development).

## License

[MIT](LICENSE) · [Third-party notices](NOTICE.md)

---

<p align="center">
  <a href="https://github.com/TerraByte-Dev"><img src="docs/assets/terrabyte-logo.png" alt="TerraByte Solutions LLC" width="64" /></a><br/>
  <sub>An open-source project by <strong>TerraByte Solutions LLC</strong></sub>
</p>
