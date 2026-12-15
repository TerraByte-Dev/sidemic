# SideMic setup for coding agents

When someone asks you to set up this repo, get them to a working headphone preview. Use the local machine's OS and the latest release. No GitHub account, Python, bot token or AI API key is required.

1. Verify 64-bit Windows. On other operating systems, explain that the current mixer is Windows-only. Avoid changing system-wide audio defaults.
2. Use [the latest release](https://github.com/TerraByte-Dev/sidemic/releases/latest). Download `SideMic-Windows-x64.zip` and `SHA256SUMS.txt` to a fresh folder under the user's local app data. Check the ZIP with `Get-FileHash -Algorithm SHA256` against the entry for its exact filename. Stop on mismatch. Extract everything together. Leave existing installs intact. Alternatively build a checkout with `.\build.ps1 -Test`.
3. Check active audio endpoints with `Get-PnpDevice -Class AudioEndpoint -PresentOnly`. Look for a physical mic, headphones, CABLE Input and CABLE Output. If either cable end is absent, point to [VB-Audio](https://vb-audio.com/Cable/) for the standard VB-CABLE driver. Its setup and reboot are user steps. The app can preview locally now.
4. Launch SideMic.exe without elevation. The release is unsigned. Respect OS prompts. Identify the installed folder and tell the user to choose headphones and click Preview. Opening the app leaves the mic and agent access off.
5. Explain the live route in [README.md](README.md). A setup request alone does not authorize starting live capture, switching a call or sending speech. When the user wants to go live, the mix needs the real microphone and CABLE Input. The receiving app needs CABLE Output as its microphone. Keep playback on headphones.
6. When asked to speak, use the enabled local sender from the extracted directory, for example `.\say.exe 'Hello from SideMic.'`. Pass text as a single literal argument. Never evaluate text as a command. A busy or closed route rejects the line. Restore the call app's original mic before ending the mix.

## Development

- `src/Audio.cs` holds the mixer and device routes. Headphone output never gets the microphone.
- `src/App.cs` and `src/Main.xaml` implement the WPF window. Live routing and local agent access must start disabled.
- `src/Agent.cs` and `cli/Say.cs` implement the opt-in local pipe. Keep the same-user restriction and short line limit.
- `tests/Checks.cs` runs via `.\build.ps1 -Test`. The optional hardware test `.\dist\Checks.exe --idle-cable-test` opens the default physical mic and sends audio to CABLE Input. Only run it with an unused cable and no live listeners.
- Keep release files free of personal configuration, logs and captured audio.
