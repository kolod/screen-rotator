#pragma once

#include <stdint.h>

#include "config.h"

struct WifiNetwork {
    char ssid[33];
    char password[65];
};

// Persistent device settings, stored in the emulated EEPROM sector.
// That sector is not touched by a normal firmware upload, so settings
// survive reflashing; only a full flash erase clears them.
struct Settings {
    uint8_t networkCount;
    WifiNetwork networks[MAX_NETWORKS];
    char deviceName[33];   // readable name, e.g. "Left monitor"
    char serverHost[65];   // PC app host; empty = find via mDNS / broadcast
    uint16_t serverPort;
    char password[65];     // device password; empty = portal and OTA open
};

namespace settings {

// Loads settings from flash; falls back to defaults if missing or corrupt.
void begin();

Settings& get();

// Writes the current settings to flash. Returns false on flash error.
bool save();

// Restores defaults and saves them.
void factoryReset();

// Network list helpers. Return false when the list is full / ssid unknown.
bool putNetwork(const char* ssid, const char* password);
bool removeNetwork(const char* ssid);
int findNetwork(const char* ssid);

}  // namespace settings
