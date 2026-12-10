# Hardware

## Schematic

Board size: 20 × 28 mm. 4-layer stackup: Top, Inner Top (+3.3V plane), Inner Bottom (GND plane), Bottom.
The USB-A plug (J1) sits on one short edge, so the board plugs straight into a USB port.

### Power

- USB VBUS (5 V) feeds the LM1117-3.3 regulator (U1) and the CH343P (U4, VDD5/VBUS).
- U1 supplies +3.3V to the ESP-12F (U2), the MPU-6500 (U3), the CH343P I/O (VIO) and the pull-up resistors.
- C2 (10 µF) is the regulator input capacitor, C3 (100 µF) the output capacitor, C1 (100 nF) decouples VBUS and C5 (100 nF) decouples the MPU-6500.
- The board has no battery or other supply: it runs only while plugged into USB.

### ESP-12F (U2) pin map

| ESP pin | Net | Connected to | Notes |
|---|---|---|---|
| GPIO4 | SDA | U3 SDA/SDI | I2C data |
| GPIO5 | SCL | U3 SCL/SCLK | I2C clock |
| GPIO12 | INT | U3 INT | MPU-6500 interrupt output |
| GPIO1 (TX) | TX | R9 470 Ω → U4 RXD | UART0, programming and logs |
| GPIO3 (RX) | RX | R10 470 Ω ← U4 TXD | UART0 |
| GPIO0 | FLASH | R2 12k pull-up, Q1 collector | Boot mode: low = UART download |
| GPIO2 | IO2 | R4 12k pull-up | Must be high at boot |
| GPIO15 | IO15 | R6 12k pull-down | Must be low at boot |
| EN | EN | R1 12k pull-up | Chip enable |
| RESET | RESET | R3 12k pull-up, Q1 collector | Reset, active low |
| GPIO13, GPIO14, GPIO16 | - | not connected | Free |
| ADC | - | not connected | Free |
| GPIO6-11 (SCLK, MISO, MOSI, CS0, IO9, IO10) | - | not connected | Used by the module's internal flash: do not use |

### MPU-6500 (U3)

- Interface: **I2C**. NCS is pulled up to +3.3V via R5, which selects I2C mode.
- I2C address: **0x68**. AD0/SDO is pulled down to GND via R8.
- WHO_AM_I (register 0x75) should read 0x70.
- FSYNC is tied to GND via R7, so frame sync is disabled.
- INT goes to GPIO12. The pin's level and its latch/pulse mode are set in INT_PIN_CFG (0x37).
- AUX_DA/AUX_CL (auxiliary I2C master) are not connected.
- The sensor is mounted on the **bottom** side of the board at 0°, under the ESP module. Because the bottom side is mirrored, check the axis mapping on real hardware before relying on it.

### USB-serial programmer (optional parts)

- U4 CH343P converts USB to UART. USB D+/D- go straight from J1 to U4.
- C4 (100 nF) decouples the CH343P internal 3.3 V regulator (V3 pin).
- Q1 (BC846BDW1T1G, dual NPN) with R11/R12 forms the standard NodeMCU-style auto-reset circuit. DTR and RTS drive RESET and GPIO0, so `esptool` can flash the board with its default reset sequence and no buttons.
- CH343P DCD, DSR, CTS, RI and ACT are not connected.
- Without the optional parts, program the module through the TX/RX/GPIO0/RESET pads using an external adapter.

### Firmware notes

- The ESP8266 I2C pins have no external pull-up resistors. Enable the internal pull-ups on GPIO4/GPIO5 (`INPUT_PULLUP`) and keep the I2C clock low (100 kHz).
- UART0 is shared between flashing and the serial log.
- Do not drive GPIO0, GPIO2 or GPIO15 from firmware in a way that changes their boot levels.

### Known hardware issues

- MPU-6500 REGOUT (pin 10) is not connected. The datasheet requires a 0.1 µF capacitor from REGOUT to GND, so the sensor may be unstable on this revision.

## BOM

- ESP-12F Module
- MPU-6500
- LM1117IMP-3.3
- CH343P (optional)
- BC846BDW1T1G (optional)
- Molex 48037-0001 USB-A connector
- Resistor 0603 12 kOhm - 8 pcs + 2 pcs (optional)
- Resistor 0603 470 Ohm - 2 pcs (optional)
- Capacitor 0805 100 nF - 2 pcs + 1 pc (optional)
- Capacitor 293D106X9010A2TE3 10 µF 10 V
- Capacitor 293D107X96R3B2TE3 100 µF 6.3 V

*The optional components for serial programmer
