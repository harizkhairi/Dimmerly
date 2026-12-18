# Dimmerly

Adjust display brightness from the Windows system tray. Dimmerly can control a laptop panel, talk directly to an external monitor, or dim a screen with a temporary software layer.

<p align="center"><img src="preview.png" width="424" alt="Dimmerly brightness slider at 50% with a sunset over mountains"></p>

**[Download Dimmerly for Windows](https://github.com/harizkhairi/Dimmerly/releases)** · [Build from source](#build-from-source)

## Get started

1. Download `Dimmerly.exe` from Releases and save it in a folder you plan to keep. The portable build is unsigned.
2. Open it and choose your display from the menu at the top if you have more than one.
3. Drag the slider or choose a preset. The lower left shows the current control method.

| Mode | What changes |
| --- | --- |
| Built-in display | Uses the laptop’s Windows WMI brightness provider. Dimmerly rounds to the nearest supported step. |
| DDC/CI | Changes hardware brightness on a compatible external monitor. Enable DDC/CI in the monitor menu if necessary. |
| Software dimming | Adds a click-through dark layer to the Windows desktop. This leaves the physical backlight unchanged. 100% clears the layer and 0% caps the layer at 75% opacity. |

Dimmerly uses software dimming when no readable hardware control is available for a desktop screen. If the display reports brightness but ignores changes, right-click the tray icon and choose **Use software dimming on all displays**. Choose **Clear software dimming** to remove all layers. Exiting or changing the display layout also clears them. Mirrored displays share one desktop layer.

## Controls

| Action | Control |
| --- | --- |
| Fine adjustment | Arrow keys |
| Five percentage points | Wheel or + / − |
| Ten percentage points | Page Up / Page Down |
| Minimum or maximum | Home / End |
| Reconnect after sleep or a cable change | F5 |
| Hide to the tray | Esc |

Click the sun in the tray to reopen the panel. Right-click it and choose **Exit** to quit. Use `Dimmerly.exe --tray` to launch hidden. Shortcuts apply while the panel has focus.

## Compatibility

Target environment is Windows 10 or 11 with .NET Framework 4.8. Hardware support depends on the display, driver and cable path. Some docks and cloned displays expose incomplete hardware information. A software layer may appear in screen captures and may not cover exclusive fullscreen apps. If display identities are ambiguous after a disconnect, reselect your display and retry.

The first prerelease was tested with an external DDC/CI monitor on Windows 11. Laptop WMI matching and level selection were tested with simulated data. Reports from additional hardware are welcome.

## Build from source

Extract the source ZIP and run these commands in PowerShell from its root.

```powershell
.\build.cmd
.\bin\Dimmerly.exe
```

The build uses the .NET Framework C# compiler, WPF, and Windows Forms. No package downloads are required. Run `.\test.cmd` for the selection and brightness tests. Adding `--inspect` also enumerates local displays without writing brightness values.
