#include "network.h"

#include <ArduinoOTA.h>
#include <ESP8266WiFi.h>
#include <ESP8266mDNS.h>
#include <WiFiUdp.h>

#include "config.h"

#if __has_include("secrets.h")
#include "secrets.h"
#else
#error "Copy include/secrets.example.h to include/secrets.h and set your Wi-Fi credentials"
#endif

namespace network {
namespace {
WiFiUDP udp;
bool wasConnected = false;

void onConnected() {
    Serial.printf("[net] connected, IP %s\n", WiFi.localIP().toString().c_str());
    MDNS.begin(DEVICE_HOSTNAME);
    ArduinoOTA.begin();
}
}  // namespace

void begin() {
    WiFi.mode(WIFI_STA);
    WiFi.hostname(DEVICE_HOSTNAME);
    WiFi.setAutoReconnect(true);
    WiFi.begin(WIFI_SSID, WIFI_PASSWORD);

    ArduinoOTA.setHostname(DEVICE_HOSTNAME);
    if (sizeof(OTA_PASSWORD) > 1) ArduinoOTA.setPassword(OTA_PASSWORD);
    ArduinoOTA.onStart([] { Serial.println("[ota] start"); });
    ArduinoOTA.onEnd([] { Serial.println("[ota] done"); });
    ArduinoOTA.onError([](ota_error_t e) { Serial.printf("[ota] error %u\n", e); });

    Serial.printf("[net] connecting to %s\n", WIFI_SSID);
}

void loop() {
    const bool now = connected();
    if (now && !wasConnected) onConnected();
    if (!now && wasConnected) Serial.println("[net] disconnected");
    wasConnected = now;

    if (now) {
        MDNS.update();
        ArduinoOTA.handle();
    }
}

bool connected() { return WiFi.status() == WL_CONNECTED; }

void sendRotation(int16_t degrees) {
    if (!connected()) return;
    char msg[48];
    const int len = snprintf(msg, sizeof(msg), "{\"rotation\":%d}", degrees);
    const IPAddress broadcast = WiFi.broadcastIP();
    udp.beginPacket(broadcast, UDP_PORT);
    udp.write(reinterpret_cast<const uint8_t*>(msg), len);
    udp.endPacket();
}

}  // namespace network
