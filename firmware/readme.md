# Firmware

PlatformIO project (Arduino core for ESP8266) for the screen-rotator board.
Hardware and pin map: [../hardware/readme.md](../hardware/readme.md).

## Build and flash

1. Copy `include/secrets.example.h` to `include/secrets.h` and set the Wi-Fi SSID and password.
2. Set the serial port in `platformio.ini` (`upload_port`, `monitor_port`; default `COM5`).
3. Build and flash: `pio run -t upload`. The on-board auto-reset circuit puts the ESP8266 into flash mode, so no buttons are needed.
4. Serial log: `pio device monitor` (115200 baud).

After the first serial flash the board can also be updated over Wi-Fi (ArduinoOTA, hostname `screen-rotator`).

## Structure

| File | Purpose |
|---|---|
| `include/config.h` | Pins, sensor axis mapping, detection and network settings |
| `src/main.cpp` | Setup and main loop |
| `src/mpu6500.*` | Minimal MPU-6500 I2C driver (accelerometer only) |
| `src/orientation.*` | Gravity vector to 0/90/180/270 with debounce |
| `src/network.*` | Wi-Fi, mDNS, OTA, UDP broadcast |

## Protocol

The board broadcasts a UDP packet to the local network on port **4210**:

```json
{"rotation":90}
```

`rotation` is 0, 90, 180 or 270. A packet is sent when the rotation changes and repeated every 5 s.

## Axis calibration

The sensor is on the bottom side of the board, so the axis mapping in `config.h`
(`SCREEN_X_AXIS`, `SCREEN_Y_AXIS` and their signs) must be confirmed on hardware.
Mount the board on the monitor, turn the monitor through each position and check that
the `[rot]` lines in the serial log match. The `[mpu]` lines show raw acceleration once a second.
