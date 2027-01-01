# Plan for version 1

Agreed on 1 January 2027. Delete this file when `v1.0.0` is released, once the README covers it.

## Controls

| Action | Type | What it does |
| --- | --- | --- |
| **Scroll** | Dial | Moves the text forwards or back by hand, paused or not |
| **Speed** | Dial | Changes the speed by 10 px/s per click, from 0 to 1000 |
| **Speed** | Button | Shows the current speed |
| **Pause or Resume** | Button | Shows whether it's paused, and the current speed |
| **Jump Back** | Button | Goes back about three lines |
| **Return to Top** | Button | Goes back to the start |
| **Show or Hide Speed** | Button | Turns the speed on the teleprompter on or off |
| **Faster**, **Slower** | Buttons | For devices without a dial |

They control every Teleprompter source at once, as the script's hotkeys do.

## Devices

| Role | MX Creative Console | Loupedeck CT |
| --- | --- | --- |
| Scroll | Dialpad's large dial | Large wheel |
| Speed | Dialpad's roller | Any small dial |
| Buttons | Keypad's LCD keys | Touchscreen keys |

- No action is specific to one device.
- Nothing needs a dial to be pressed.
- There is no default profile, because Logitech says those are only for plugins linked to an application. The README will suggest a layout.
- Scroll starts at one line per click, then is tuned on both devices.

## Connecting to OBS

- Use .NET's own websocket client and SHA-256, with no NuGet packages.
- Connect only to OBS on this computer (`127.0.0.1`). OBS on another computer is out of scope, because it would mean storing a password.
- Read the port and password from OBS's websocket settings file each time it connects.
- Keep up to date from OBS's `InputSettingsChanged` events, and reconnect automatically.
- The plugin status says if OBS is closed, its websocket server is off, or there's no Teleprompter source.
- **Scroll** changes the source's `scroll_by` setting, so it needs `teleprompter.lua` v3.1.0 or later. The other actions work with v3.0.0.

## Security

| Risk | What we do |
| --- | --- |
| The OBS password leaks | Read it when connecting. Never save, log or display it. |
| The password goes to another computer | Connect only to `127.0.0.1`. |
| Bad or unexpected messages | Limit their size, check every value and ignore what isn't recognised. |
| The path of the user's script appears in logs | Never log the source's settings. |

## Steps

1. Done: connection, with login, reconnecting and teleprompter state, tested against a fake OBS.
2. Buttons.
3. Dials, grouping fast turns together.
4. Testing on both devices.
5. Release `v1.0.0` on GitHub.
