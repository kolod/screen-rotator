#pragma once

#include <stdint.h>

// ---- Board pins (see ../hardware/readme.md) ----
constexpr uint8_t PIN_I2C_SDA = 4;   // GPIO4  -> MPU-6500 SDA
constexpr uint8_t PIN_I2C_SCL = 5;   // GPIO5  -> MPU-6500 SCL
constexpr uint8_t PIN_MPU_INT = 12;  // GPIO12 <- MPU-6500 INT

// No external I2C pull-ups on this board: keep the bus slow.
constexpr uint32_t I2C_CLOCK_HZ = 100000;

// ---- MPU-6500 ----
constexpr uint8_t MPU_I2C_ADDR = 0x68;  // AD0 tied to GND via R8

// ---- Gravity reporting ----
// The device does not decide the screen rotation: it can sit in a USB port at
// any angle. It reports the gravity vector, and the PC app turns it into a
// rotation using a per-device calibration (landscape + portrait positions).
constexpr uint32_t SAMPLE_PERIOD_MS = 20;      // 50 Hz
constexpr float FILTER_ALPHA = 0.25f;          // low-pass filter weight of a new sample
constexpr float STILL_ANGLE_DEG = 1.5f;        // movement smaller than this counts as still
constexpr uint32_t STILL_TIME_MS = 300;        // must be still this long before reporting
constexpr float REPORT_ANGLE_DEG = 2.0f;       // report when the settled vector moved more than this

// ---- Firmware ----
constexpr char FW_VERSION[] = "0.3.0";

// ---- Network ----
// Device ID, hostname and setup access point name: "<prefix>-xxxx",
// where xxxx are the last two bytes of the MAC address.
constexpr char DEVICE_ID_PREFIX[] = "screen-rotator";
constexpr uint16_t DEFAULT_SERVER_PORT = 4210;  // PC app port; also the UDP broadcast port
constexpr uint32_t HEARTBEAT_PERIOD_MS = 5000;  // resend current state periodically

constexpr uint8_t MAX_NETWORKS = 5;             // saved Wi-Fi networks
constexpr uint32_t WIFI_ATTEMPT_TIMEOUT_MS = 8000;
constexpr uint32_t WIFI_RETRY_PERIOD_MS = 15000;      // between connection attempts
constexpr uint32_t WIFI_RETRY_PERIOD_AP_MS = 60000;   // same, while someone may use the setup page
constexpr uint32_t SETUP_AP_AFTER_MS = 60000;         // open the setup AP after this long offline
// After joining a network the setup AP closes once nobody has been connected
// to it for SETUP_AP_EMPTY_MS, and at the latest after SETUP_AP_LINGER_MS.
// The delay lets a phone on the setup AP see that the connection worked.
constexpr uint32_t SETUP_AP_EMPTY_MS = 5000;
constexpr uint32_t SETUP_AP_LINGER_MS = 120000;

// ---- Web portal ----
constexpr char WEB_USER[] = "admin";            // user name for the device password
