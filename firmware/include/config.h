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

// Axis mapping from sensor frame to screen frame.
// The sensor sits on the bottom side of the board, so the mapping has to be
// confirmed on real hardware: tilt the board and watch the serial log.
// SCREEN_X/Y pick a sensor axis (0 = X, 1 = Y, 2 = Z); SIGN flips it.
constexpr uint8_t SCREEN_X_AXIS = 0;
constexpr int8_t SCREEN_X_SIGN = 1;
constexpr uint8_t SCREEN_Y_AXIS = 1;
constexpr int8_t SCREEN_Y_SIGN = 1;

// ---- Orientation detection ----
constexpr uint32_t SAMPLE_PERIOD_MS = 20;      // 50 Hz
constexpr float MIN_PLANE_G = 0.5f;            // ignore when the screen lies flat
constexpr float SNAP_TOLERANCE_DEG = 30.0f;    // accept +-30 deg around 0/90/180/270
constexpr uint32_t STABLE_TIME_MS = 500;       // orientation must hold this long

// ---- Firmware ----
constexpr char FW_VERSION[] = "0.2.0";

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
