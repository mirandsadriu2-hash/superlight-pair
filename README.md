**English** | [Shqip](README.sq.md)

<img src="logo.png" width="96" alt="">

# Superlight Pair

Pairs a Logitech PRO X Superlight (first generation) with a LIGHTSPEED `C547` dongle, without G HUB.

[**Download the latest version**](https://github.com/mirandsadriu2-hash/superlight-pair/releases/latest)

![The program window](docs/board-en.png)

Unofficial program, not affiliated with Logitech.

## How to use it

1. Plug the dongle into the PC and connect the mouse with its cable.
2. If G HUB is open, close it with Quit from its icon near the clock.
3. Open `Superlight-Pair.exe`, press **PAIR** and follow the steps on screen. With a keyboard, use Tab and Enter.

If the dongle already has a mouse stored, the program asks before deleting it. This cannot be undone: that mouse would have to be paired again.

The **Shqip / English** button at the top right changes the language. The program remembers your choice.

## With more than one device

Dongles are listed on the left, mice on a cable on the right. Click one in each list; with a keyboard, use Tab and Space. If there is only one, it is chosen for you.

To tell dongles apart, unplug one from the PC: it disappears from the list.

## Removing a pairing

Press **Remove pairing** and confirm. No cable is needed, but G HUB must be closed. After that the mouse works only with a cable, until you pair it again.

## Log

The program writes `superlight-pair.log` next to itself: actions, device state, dongle messages while pairing, and errors. It contains the serial numbers of your mice and stays on your PC. At 512 KB it starts a new file and keeps one old one (`.old`).

The dongle is read when the program opens, when something changes on USB, when G HUB opens or closes, and when you do something. Otherwise the program leaves it alone.

## Limits

- Only `C547` dongles and `C094` mice.
- Pairing and removing a pairing were tested with one real dongle and one real mouse. Several dongles at once were tested only in simulation.
- It does not change the firmware.

## Building

`build.ps1` builds the program with the compiler that comes with Windows and runs the tests.
