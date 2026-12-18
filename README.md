# Dimmerly

Adjust an external monitor’s hardware brightness from the Windows system tray. Dimmerly uses DDC/CI to change the monitor’s own brightness setting and reads it back to confirm the change.

<p align="center">
  <img src="preview.png" width="424" alt="Dimmerly at 50% brightness with a sunset over mountains, a slider and four presets">
</p>

## Build and run

Use Windows with .NET Framework 4.8 and a monitor that supports DDC/CI. Enable DDC/CI in the monitor’s on-screen menu if needed.

Download the repository using **Code → Download ZIP**, extract it, and open PowerShell in the extracted folder. Run these commands to compile and launch Dimmerly.

```powershell
.\build.cmd
.\bin\Dimmerly.exe
```

The script uses the C# compiler included with .NET Framework. It embeds the panel layout and icon in the executable. You can move the resulting `Dimmerly.exe` to a folder of your choice.

## Use Dimmerly

Click the sun in the system tray to open the panel. Choose a display if several are available, then drag the slider or select **25%**, **50%**, **75%** or **100%**. The landscape changes as you move the slider. **Brightness confirmed** means the monitor reported the requested level.

| Control | Action |
| --- | --- |
| Arrow keys | Adjust by 1 percentage point |
| Mouse wheel or the − / + buttons | Adjust by 5 points |
| Page Up / Page Down | Adjust by 10 points |
| Home / End | Set the minimum or maximum |
| F5 or the refresh button | Reconnect and read the current brightness |
| Esc or the close button | Hide the panel in the tray |

Keyboard controls work while the panel has focus. Right-click the tray icon and choose **Exit** to quit. Run `Dimmerly.exe --tray` to start with the panel hidden.

## If the display goes offline

Wake the monitor and press **F5**. Dimmerly opens a fresh connection each time you open or refresh the panel. If a write fails with one monitor connected, Dimmerly reconnects and retries the adjustment. If the display configuration changes, check the selected monitor before trying again.

The app targets external monitors with DDC/CI. It has been tested on a single Philips 27E2N1500L over HDMI. Other models, docks and multi-monitor configurations may behave differently. Built-in laptop brightness controls are outside the current scope.

## Source

- [Dimmerly.cs](Dimmerly.cs) handles the tray, input events, display discovery and hardware communication.
- [Dimmerly.xaml](Dimmerly.xaml) defines the WPF panel, landscape and controls.
- [build.cmd](build.cmd) builds the Windows executable without downloading dependencies.
