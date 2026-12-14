#pragma once

#include <Arduino.h>
#include <IPAddress.h>
#include <stdint.h>

#include <vector>

#include "mpu6500.h"

// Wi-Fi station with several saved networks, setup access point with captive
// DNS, mDNS, OTA updates and the gravity message to the PC app.
namespace network {

void begin();
void loop();

bool connected();
bool setupApActive();

// "screen-rotator-xxxx": hostname, mDNS name and setup AP name.
const char* deviceId();

IPAddress setupApIp();

struct ScanEntry {
    String ssid;
    int32_t rssi;
    bool secure;
};

// Scans for networks in range and returns them, strongest first, one entry
// per SSID, hidden networks left out. Blocks for up to about 6 s.
const std::vector<ScanEntry>& scan();

// Opens the setup AP now. If connected to a network, it closes again by the
// usual rules (nobody connected for a few seconds, or the linger time).
void openSetupAp();

// Call after the saved network list changes: the device reconnects using the new list.
void reloadNetworks();

// Call after the device password changes: OTA uses it.
void reloadPassword();

// Sends {"id":"<id>","g":[x,y,z]} (gravity in g, device axes) to the PC app by
// UDP: to the configured server host if set, otherwise as a broadcast.
void sendGravity(const Vec3& g);

}  // namespace network
