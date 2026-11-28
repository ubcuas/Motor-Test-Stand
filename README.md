# Motor Test Stand

The UAS Motor Test Stand provides the hardware, firmware, and host GUI to run, benchmark, and collect telemetry from drone motors and propellers. It measures thrust via load cells, electrical current, and voltage while controlling ESC throttle.

The PCB project can be found on the [UAS Altium](https://ubcuas.365.altium.com/designs/16C96F44-8F7B-46F3-9529-7755D9D40FE4#design).


## System Architecture

```mermaid
flowchart TB
    subgraph HOST["Host (Windows)"]
        GUI["UAS Thrustlink GUI<br/>control, plots, XLS export"]
    end

    subgraph BOARD["Thrust stand board (v2)"]
        USB["CH340<br/>USB-to-UART"]
        MCU["STM32G431<br/>firmware"]
        CELLS["6× HX717<br/>force ADCs"]
        SENSE["Voltage and<br/>current sensing"]
        EEPROM["M24C01-W EEPROM<br/>calibration"]
    end

    ESC["ESC + motor"]

    GUI <-->|USB serial| USB
    USB <-->|"UART, 250000 baud"| MCU
    CELLS -->|force| MCU
    SENSE -->|analog| MCU
    MCU <-->|I2C| EEPROM
    MCU -->|50 Hz PWM| ESC
```

The GUI sends throttle commands and the board returns throttle, voltage, current, and six force readings. If throttle is above `1000` µs and no valid command arrives for `500` ms, the firmware drops it back to `1000` µs.


## Hardware Setup

### Thrust Stand Hardware
- **Motor Thrust Stand** (6× HX717 load cells)
- **T-Motor FLAME 60A HV ESC** (or Alpha 60A 12S)
- **T-Motor MN605-S KV170 Motor**
  - KV Rating: 170 KV
  - Max Thrust: 8.6 kg
  - Recommended Propeller: T-Motor P22×6.6" (20"–22" range)
  - Rated Voltage (LiPo): 6S–12S (typically operated on 12S / ~48 V)
  - Max Power (180 s): 1700 W
  - Peak Current (180 s): 35 A
  - Ingress Protection: IP45 (dust and water resistant)
- **T-Motor Carbon Propeller**
- **6S–12S LiPo Battery**

### Wiring Steps
1. Connect the three motor phase wires to the ESC.
2. Connect the ESC PWM signal connector to the 3-pin header on the board:
   - **White** = PWM signal
   - **Black/Brown** = GND
3. Connect the board's **UART** port to the PC.
4. Connect the **6S–12S LiPo battery** to the ESC power leads (ensure throttle is at minimum `1000` µs and the propeller area is clear before connecting power).


## Host Interface & Data Export

### Running the Host Interface
1. Launch the interface via the Visual Studio project or the compiled `.exe`.
2. Click **REFRESH**, select the board's COM port, and click **Connect** (`250000` baud, 8N1).
3. Verify the serial log starts streaming timestamped lines (`[hh:mm:ss:fff] ...`).

### Live Graphing & Data Export
While connected, the host GUI plots incoming telemetry in real time so you can monitor throttle, voltage, current, and load cell readings live during a test.

After a run, the logged session can be exported to an `.xls` spreadsheet containing the following columns:

| Column | Description | Example |
| :--- | :--- | :--- |
| `Timestamp` | Host timestamp (`hh:mm:ss:fff`) | `11:32:56:7...` |
| `Throttle` | Commanded ESC PWM pulse width (µs) | `1000` |
| `V` | Measured bus voltage (V) | `24.021` |
| `C` | Measured current draw (A) | `0` |
| `F1`–`F6` | Individual HX717 load cell force readings | `0` |
| `Message` | Diagnostic or status notes (e.g., `NO FORCE DATA` or EEPROM output) | *(blank during normal logging)* |


## Testing Checklist

> **Safety:** Wear safety glasses and hearing protection at all times during testing.

### Before Testing
- Put on PPE (safety glasses and hearing protection)
- Run interface software
- Establish serial connection
- Mount motor
- Plug in the power supply
- Calibrate ESC (see [ESC Calibration](#esc-calibration))
- Check the direction of rotation (see [Direction of Rotation](#direction-of-rotation))
- Unplug power supply
- Secure stand down
- Install propeller
- Clear the area around the propeller
- Warn people nearby
- Clear serial log

### During Testing
- Plug in the battery
- Have a person behind the stand ready to send the stop signal from the software

### After Testing
- Unplug battery
- Check battery voltage
- Disconnect in software
- Save log
- Remove propeller
- Dismount motor
- Clean up

### Direction of Rotation
The direction of the motor rotation can be arbitrarily chosen, but the propeller must match (the leading edge of the propeller must cut the air).


## Calibration

### ESC Calibration
*These steps are specifically for the T-Motor 60A FLAME ESC. For other ESCs, refer to the manufacturer's user manual.*

1. Ensure there is no power to the ESC and a motor is connected (propeller removed).
2. Set the throttle to 100% (`2000` µs pulse).
3. Apply nominal voltage to the ESC.
4. After two beeps, quickly set the throttle to 0% (`1000` µs pulse).
5. The ESC will output a long beep, indicating calibration is complete.

### Voltage Calibration
Send the following serial commands to calibrate voltage:
- `V<offset>` (e.g., `V420.69`) — applies a relative offset to the voltage.
- `v<slope>` (e.g., `v420.69`) — applies a relative slope multiplier to the voltage.

**Steps:**
1. Set the voltage to zero.
2. Apply voltage offset (`V`) to zero the reading.
3. Set the voltage to nominal.
4. Record the ratio between the test voltage and the read voltage.
5. Apply the ratio (`v`).

### Current Calibration
Send the following serial commands to calibrate current:
- `A<offset>` (e.g., `A420.69`) — applies a relative offset to the current.
- `a<slope>` (e.g., `a420.69`) — applies a relative slope multiplier to the current.

**Steps:**
1. Make sure no current is drawn.
2. Apply current offset (`A`) to zero the reading.
3. Adjust the voltage to nominal, then set the power supply current limit to zero (the voltage will drop).
4. Short the output power port (going to the ESC) on the board.
5. Slowly increase the current limit (`3 A` is sufficient).
6. Record the test current and the read current.
7. Unshort the output power port.
8. Apply the ratio (`a`).


## Firmware Development

### Prerequisites

**Programs**
- **VS Code** (for editing and building with CMake/Ninja)
- **Visual Studio** (for running/building the host GUI interface)
- **STM32CubeIDE** (provides the ARM GCC toolchain / optional debugging)
- **STM32CubeProgrammer** (for flashing firmware over USB)
- **STM32CubeMX** (for peripheral/pinout regeneration)

**Command-Line Tools**
- **CMake** and **Ninja** — install via PowerShell:
  ```powershell
  winget install Kitware.CMake Ninja-build.Ninja
  ```

**VS Code Extensions**
- **C/C++** (Microsoft)
- **CMake Tools** (Microsoft)

### Building (Using VS Code)
1. Connect to the board's USB port.
2. Open the `firmware\v2` folder in VS Code.

**Method A: VS Code Build Tasks (Keyboard Shortcut)**
1. Press `Ctrl + Shift + B`.
2. Select **Build Debug** (or **Build Release**).
3. VS Code will automatically run CMake configuration and compile all files.

**Method B: CMake Tools Extension UI**
1. In the bottom blue Status Bar, click the **Build Variant** selector and pick `[Debug]`.
2. Click **Build** (or press `F7`).

**Method C: Integrated Terminal**
Open a PowerShell terminal in VS Code (`Ctrl + ~`) and run:
```powershell
cmake -S . -B build/Debug -G Ninja -DCMAKE_BUILD_TYPE=Debug
cmake --build build/Debug
```

**Build Outputs**
All build artifacts are generated in `firmware\v2\build\Debug\`:
- `ThrustStand.hex` — Ready to flash using STM32CubeProgrammer.
- `ThrustStand.elf` — Used for debugging sessions (includes symbols and line mapping).
- `ThrustStand.bin` — Raw binary image.
- `ThrustStand.map` — Linker memory allocation map.

### Flashing
In **STM32CubeProgrammer**:
1. Put the board into bootloader mode: hold **BOOT0**, press and release **RESET**, then release **BOOT0**.
2. Select **USB** and click **Connect** on the right.
3. Go to the **Erasing & Programming** tab → **Browse** → select `ThrustStand.hex`.
4. Click **Start Programming** to flash the firmware.
5. Press **RESET** to boot into the new firmware.


## Serial Protocol & Reference

### Serial Settings
- **Baud Rate:** `250000`
- **Format:** 8 data bits, No parity, 1 stop bit (8N1), no flow control
- **Line Termination:** `\n` or `\r`

### Telemetry Output Format
One line is transmitted per completed HX717 conversion:
```text
Throttle: 1000  V: 24.120  C: 0.450  F1: 0.012  F2: -0.005  F3: 0.001  F4: 0.000  F5: 0.003  F6: -0.002
```

> **Note:** Total thrust is calculated by the host interface as the sum of `F1` through `F3` (`F1 + F2 + F3`); the current hardware setup leaves `F4` through `F6` disconnected.

If no force read completes for **> 500 ms**, the firmware outputs a diagnostic line so the serial feed never goes silent:
```text
Throttle: 1000  V: 24.120  C: 0.450  NO FORCE DATA  DOUT=0x0010  PC=0
```
- `DOUT`: Bitmask of `GPIOB->IDR` across all 6 load cell pins. A `1` bit means that HX717 is not signaling data-ready (still converting, unpowered, or disconnected).
- `PC`: Current `PulseCounter` (`0` = idle waiting for all `DOUT` lines low; `1–25` = clock read in progress).

### ESC Throttle Safety & Failsafe
- **Double-Confirmation:** Any new throttle command (`P1000`–`P2000`) must be received **twice consecutively with the same value** before the PWM output updates.
- **500 ms Failsafe Timeout:** If throttle is above `1000` µs and no valid `P` command arrives within **500 ms**, the firmware automatically cuts the PWM output back to `1000` µs (motor off) and resets the double-confirmation state. The host must continuously resend the `P` command (e.g., every 100–200 ms) as a keepalive while the motor is running.

### UART Commands Reference
All readings are computed as `Value = Raw × mult - offset`. Calibration commands (`f`, `F`, `v`, `V`, `a`, `A`) can be sent from the interface software, take effect immediately, and are saved to EEPROM automatically.

| Command | Action | Format / Example | Effect |
| :--- | :--- | :--- | :--- |
| `P` | Set ESC Throttle | `P1200` (`P1000`–`P2000`) | Sets PWM pulse width in µs (must be sent twice to apply; acts as 500 ms failsafe keepalive) |
| `f` | Scale Load Cell (`1`–`6`) | `f11.05` | Multiplies Cell 1 `mult` and `offset` by `1.05` (+5%) |
| `F` | Tare / Offset Load Cell (`1`–`6`) | `F1-0.20` | Adds `-0.20` to Cell 1 `offset` (shifts output by `+0.20`) |
| `v` | Scale Voltage | `v1.02` | Multiplies Voltage `mult` and `offset` by `1.02` |
| `V` | Offset Voltage | `V0.10` | Adds `0.10` to Voltage `offset` (shifts output by `-0.10` V) |
| `a` | Scale Current | `a1.00` | Multiplies Current `mult` and `offset` by `1.00` |
| `A` | Offset Current | `A0.05` | Adds `0.05` to Current `offset` (shifts output by `-0.05` A) |
| `e` / `E` | Print EEPROM | `e` | Re-reads EEPROM and prints all calibration constants |

**Example `e` Command Output**
```text
--- EEPROM CALIBRATION ---
V: mult=0.015522, offset=-0.000
A: mult=0.037735, offset=73.320
Cell 1: mult=1.000000, offset=0.000
Cell 2: mult=1.000000, offset=0.000
Cell 3: mult=1.000000, offset=0.000
Cell 4: mult=1.000000, offset=0.000
Cell 5: mult=1.000000, offset=0.000
Cell 6: mult=1.000000, offset=0.000
```

### EEPROM Memory Map
Stored as 16 little-endian 32-bit floats across four 16-byte pages (`0x00`–`0x3F`):

| Page Address | `+0x00`..`+0x03` | `+0x04`..`+0x07` | `+0x08`..`+0x0B` | `+0x0C`..`+0x0F` |
| :--- | :--- | :--- | :--- | :--- |
| **`0x00`** | `V mult` | `V offset` | `A mult` | `A offset` |
| **`0x10`** | `F1 mult` | `F1 offset` | `F2 mult` | `F2 offset` |
| **`0x20`** | `F3 mult` | `F3 offset` | `F4 mult` | `F4 offset` |
| **`0x30`** | `F5 mult` | `F5 offset` | `F6 mult` | `F6 offset` |


## Troubleshooting

- **`NO FORCE DATA DOUT=0xXXXX PC=0` in serial log:** All six HX717 `DOUT` lines must be low before a read begins. Check the hex bitmask in `DOUT` to identify which `GPIOB` cell pin is stuck high (disconnected, unpowered, or faulty wiring).
- **Motor does not spin when sending `P` commands:** Ensure the command is 4 digits in the `1000`–`2000` range, terminated with `\n` or `\r`, and sent **twice** in a row to pass double-confirmation.
- **Motor shuts off after 0.5 seconds:** The 500 ms ESC failsafe tripped. Verify the host software is continuously resending the `P` command every 100–200 ms.
- **Garbled serial output:** Confirm the serial port is set to `250000` baud, 8N1.