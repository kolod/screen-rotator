#include "settings.h"

#include <Arduino.h>
#include <EEPROM.h>

namespace settings {
namespace {
constexpr uint32_t MAGIC = 0x53525431;  // "SRT1"
constexpr uint16_t LAYOUT_VERSION = 1;  // bump when Settings changes

struct Stored {
    uint32_t magic;
    uint16_t version;
    Settings data;
    uint32_t crc;
};
static_assert(sizeof(Stored) <= 4096, "EEPROM emulation is limited to one 4 KB sector");

Settings current;

uint32_t crc32(const uint8_t* p, size_t len) {
    uint32_t crc = 0xFFFFFFFF;
    while (len--) {
        crc ^= *p++;
        for (int i = 0; i < 8; ++i) crc = (crc >> 1) ^ (0xEDB88320 & (0 - (crc & 1)));
    }
    return ~crc;
}

void setDefaults() {
    memset(&current, 0, sizeof(current));
    current.serverPort = DEFAULT_SERVER_PORT;
}

void copy(char* dst, const char* src, size_t size) {
    strncpy(dst, src, size - 1);
    dst[size - 1] = '\0';
}
}  // namespace

void begin() {
    EEPROM.begin(sizeof(Stored));
    Stored stored;
    EEPROM.get(0, stored);
    const bool valid = stored.magic == MAGIC && stored.version == LAYOUT_VERSION &&
                       stored.crc == crc32(reinterpret_cast<const uint8_t*>(&stored.data), sizeof(stored.data)) &&
                       stored.data.networkCount <= MAX_NETWORKS;
    if (valid) {
        current = stored.data;
        Serial.printf("[cfg] loaded, %u network(s)\n", current.networkCount);
    } else {
        setDefaults();
        Serial.println("[cfg] no valid settings, using defaults");
    }
}

Settings& get() { return current; }

bool save() {
    Stored stored;
    stored.magic = MAGIC;
    stored.version = LAYOUT_VERSION;
    stored.data = current;
    stored.crc = crc32(reinterpret_cast<const uint8_t*>(&stored.data), sizeof(stored.data));
    EEPROM.put(0, stored);
    const bool ok = EEPROM.commit();
    Serial.printf("[cfg] save %s\n", ok ? "ok" : "FAILED");
    return ok;
}

void factoryReset() {
    setDefaults();
    save();
}

int findNetwork(const char* ssid) {
    for (int i = 0; i < current.networkCount; ++i) {
        if (strcmp(current.networks[i].ssid, ssid) == 0) return i;
    }
    return -1;
}

bool putNetwork(const char* ssid, const char* password) {
    int i = findNetwork(ssid);
    if (i < 0) {
        if (current.networkCount >= MAX_NETWORKS) return false;
        i = current.networkCount++;
        copy(current.networks[i].ssid, ssid, sizeof(current.networks[i].ssid));
    }
    copy(current.networks[i].password, password, sizeof(current.networks[i].password));
    return true;
}

bool removeNetwork(const char* ssid) {
    const int i = findNetwork(ssid);
    if (i < 0) return false;
    for (int j = i; j + 1 < current.networkCount; ++j) current.networks[j] = current.networks[j + 1];
    --current.networkCount;
    memset(&current.networks[current.networkCount], 0, sizeof(WifiNetwork));
    return true;
}

}  // namespace settings
