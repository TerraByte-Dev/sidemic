# SideMic

**Give your AI a voice in your call.** Talk normally while your coding agent speaks, type a line yourself, or play a WAV. SideMic mixes both voices into one virtual microphone on Windows. When you talk, the second voice gets quieter.

**[Download SideMic for Windows x64](https://github.com/TerraByte-Dev/sidemic/releases/latest/download/SideMic-Windows-x64.zip)** · [Hear the 9-second demo](https://github.com/TerraByte-Dev/sidemic/raw/refs/heads/main/assets/voice-test.wav) · [Setup guide for agents](CLAUDE.md)

## Paste this into your coding agent

```text
Set up https://github.com/TerraByte-Dev/sidemic on this Windows PC. Follow AGENTS.md. Get me to headphone preview and show me how to let you speak.
```

Use a local agent that can download files and run commands on your PC. For a manual install, extract the entire release ZIP and open **SideMic.exe**. Try **Preview** with headphones on. This works before installing a virtual cable.

![SideMic with separate microphone and voice meters, headphone monitoring and a voice level slider](docs/sidemic.png)

## Connect a call

1. Install [VB-CABLE from VB-Audio](https://vb-audio.com/Cable/) if missing. Extract the driver package, run its setup as administrator and restart Windows. The driver is distributed separately. Check its terms for your use.
2. Choose your **real microphone**, **CABLE Input** and **headphones** in SideMic. Check **Hear the voice during calls** if you want to hear the second voice too. This never feeds your mic back into your headphones.
3. Click **Start mix**. In your voice app, change its microphone to **CABLE Output**. Leave its speakers on your headphones. The cable names describe opposite ends of the same connection.
4. Type a line, choose **Demo**, or **Load WAV**. Click **Speak live**. Use **Esc** to interrupt the voice. Your mic keeps working.
5. When finished, switch the voice app back to your real mic **before** clicking **End mix** or closing SideMic.

Use a dedicated cable. Every app listening to that cable can hear the live mix. A physical mic mute silences your mic alone. Mute in the call app to silence both. Use headphones to prevent acoustic feedback. Let people know when you use generated speech.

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

## Build from source

From the repository root in Windows PowerShell, run `.\build.ps1 -Test`, then launch `.\dist\SideMic.exe`. The script uses the Windows .NET Framework C# compiler, verifies two pinned NAudio packages from NuGet, and writes to `dist`. The standard checks exercise in-memory audio, Windows TTS, UI layout and local IPC without sending sound to a device. Run them with any live SideMic session closed.

[MIT license](LICENSE) · [Third-party notices](NOTICE.md)
