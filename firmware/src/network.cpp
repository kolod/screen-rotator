#include "network.h"

#include <ArduinoOTA.h>
#include <DNSServer.h>
#include <ESP8266WiFi.h>
#include <ESP8266mDNS.h>
#include <WiFiUdp.h>

#include <algorithm>

#include "config.h"
#include "settings.h"

namespace network {
namespace {
// Not the ESP8266 default 192.168.4.1: that subnet is common on home
// networks too, and a laptop wired to such a network cannot reach the AP.
const IPAddress AP_IP(172, 31, 250, 1);
const IPAddress AP_MASK(255, 255, 255, 0);
constexpr uint16_t DNS_PORT = 53;
constexpr uint32_t SCAN_TIMEOUT_MS = 6000;

DNSServer dns;
WiFiUDP udp;
char id[32];

// ---- Station connection: a non-blocking state machine ----
//   IDLE -> SCANNING -> CONNECTING (strongest saved network in range)
//        -> next candidate on timeout -> IDLE (retry after a pause)
enum class Link { IDLE, SCANNING, CONNECTING, CONNECTED };
Link link = Link::IDLE;

std::vector<ScanEntry> scanCache;
uint32_t scanGeneration = 0;  // incremented on every finished scan
uint32_t scanWaitGeneration = 0;
uint32_t scanStartedMs = 0;

std::vector<int> candidates;  // indexes into settings networks, strongest first
size_t candidateIndex = 0;
uint32_t connectStartedMs = 0;
uint32_t nextAttemptMs = 0;   // 0 = attempt now

bool apOn = false;
bool servicesStarted = false;
bool reloadPending = false;
uint32_t offlineSinceMs = 0;
uint32_t connectedSinceMs = 0;
uint32_t apEmptySinceMs = 0;  // 0 = someone is connected to the setup AP

// Copies finished scan results into scanCache. Returns false if no scan finished.
bool collectScan() {
    const int n = WiFi.scanComplete();
    if (n < 0) return false;  // running (-1) or not started (-2)
    scanCache.clear();
    for (int i = 0; i < n; ++i) {
        const String ssid = WiFi.SSID(i);
        if (ssid.isEmpty()) continue;
        auto same = std::find_if(scanCache.begin(), scanCache.end(), [&](const ScanEntry& e) { return e.ssid == ssid; });
        const int32_t rssi = WiFi.RSSI(i);
        if (same != scanCache.end()) {
            same->rssi = std::max(same->rssi, rssi);  // several APs of one network
            continue;
        }
        scanCache.push_back({ssid, rssi, WiFi.encryptionType(i) != ENC_TYPE_NONE});
    }
    WiFi.scanDelete();
    std::sort(scanCache.begin(), scanCache.end(), [](const ScanEntry& a, const ScanEntry& b) { return a.rssi > b.rssi; });
    ++scanGeneration;
    return true;
}

void startScan() {
    if (WiFi.scanComplete() == WIFI_SCAN_RUNNING) return;
    WiFi.scanNetworks(true);  // async
    scanStartedMs = millis();
    scanWaitGeneration = scanGeneration;
}

// Builds the candidate list from the last scan: saved networks in range,
// strongest first. Hidden networks are not supported: trying networks that
// are not in range blocks the radio and disturbs the setup AP.
void pickCandidates() {
    candidates.clear();
    candidateIndex = 0;
    for (const ScanEntry& e : scanCache) {
        const int i = settings::findNetwork(e.ssid.c_str());
        if (i >= 0) candidates.push_back(i);
    }
}

void connectToCandidate() {
    const WifiNetwork& n = settings::get().networks[candidates[candidateIndex]];
    Serial.printf("[net] connecting to %s\n", n.ssid);
    WiFi.begin(n.ssid, n.password);
    connectStartedMs = millis();
    link = Link::CONNECTING;
}

void giveUp(uint32_t now) {
    link = Link::IDLE;
    nextAttemptMs = now + (apOn ? WIFI_RETRY_PERIOD_AP_MS : WIFI_RETRY_PERIOD_MS);
}

void startAp() {
    WiFi.mode(WIFI_AP_STA);
    WiFi.softAPConfig(AP_IP, AP_IP, AP_MASK);
    WiFi.softAP(id);
    dns.setErrorReplyCode(DNSReplyCode::NoError);
    dns.start(DNS_PORT, "*", AP_IP);  // answer every name with our IP: captive portal
    apOn = true;
    Serial.printf("[net] setup AP \"%s\" at %s\n", id, AP_IP.toString().c_str());
}

void stopAp() {
    dns.stop();
    WiFi.softAPdisconnect(true);
    WiFi.mode(WIFI_STA);
    apOn = false;
    apEmptySinceMs = 0;
    Serial.println("[net] setup AP closed");
}

void closeApWhenDone(uint32_t now) {
    if (WiFi.softAPgetStationNum() > 0) {
        apEmptySinceMs = 0;
    } else if (!apEmptySinceMs) {
        apEmptySinceMs = now;
    }
    const bool empty = apEmptySinceMs && now - apEmptySinceMs >= SETUP_AP_EMPTY_MS;
    if (empty || now - connectedSinceMs >= SETUP_AP_LINGER_MS) stopAp();
}

void onConnected(uint32_t now) {
    link = Link::CONNECTED;
    connectedSinceMs = now;
    Serial.printf("[net] connected to %s, IP %s\n", WiFi.SSID().c_str(), WiFi.localIP().toString().c_str());
    if (!servicesStarted) {
        ArduinoOTA.begin();  // also starts mDNS with our hostname
        MDNS.addService("http", "tcp", 80);
        servicesStarted = true;
    }
}

void linkLoop(uint32_t now) {
    const Settings& s = settings::get();
    collectScan();  // pick up any finished scan, ours or the web page's

    switch (link) {
        case Link::IDLE:
            if (s.networkCount == 0 || (nextAttemptMs && static_cast<int32_t>(now - nextAttemptMs) < 0)) break;
            nextAttemptMs = 0;
            startScan();
            link = Link::SCANNING;
            break;

        case Link::SCANNING:
            if (scanGeneration != scanWaitGeneration) {
                pickCandidates();
                if (candidates.empty()) {
                    Serial.println("[net] no saved network in range");
                    giveUp(now);
                } else {
                    connectToCandidate();
                }
            } else if (now - scanStartedMs > SCAN_TIMEOUT_MS) {
                giveUp(now);
            }
            break;

        case Link::CONNECTING:
            if (WiFi.status() == WL_CONNECTED) {
                onConnected(now);
            } else if (now - connectStartedMs > WIFI_ATTEMPT_TIMEOUT_MS) {
                WiFi.disconnect();
                if (++candidateIndex < candidates.size()) {
                    connectToCandidate();
                } else {
                    Serial.println("[net] could not connect");
                    giveUp(now);
                }
            }
            break;

        case Link::CONNECTED:
            if (WiFi.status() != WL_CONNECTED) {
                Serial.println("[net] disconnected");
                offlineSinceMs = now;
                WiFi.disconnect();  // stop the SDK's own reconnect; we pick the network
                giveUp(now);
                nextAttemptMs = now + 2000;  // a short pause, then look again
            }
            break;
    }
}
}  // namespace

void begin() {
    uint8_t mac[6];
    WiFi.macAddress(mac);
    snprintf(id, sizeof(id), "%s-%02x%02x", DEVICE_ID_PREFIX, mac[4], mac[5]);

    // Settings live in our own storage, not the SDK's. Clear any network the
    // SDK saved earlier (e.g. by older firmware): otherwise it keeps trying
    // to join it in the background, and the scanning breaks the setup AP.
    station_config sdkConfig;
    if (wifi_station_get_config_default(&sdkConfig) && sdkConfig.ssid[0]) {
        Serial.println("[net] clearing network saved by the SDK");
        WiFi.persistent(true);
        WiFi.disconnect(true);
    }
    WiFi.persistent(false);
    WiFi.mode(WIFI_STA);
    WiFi.hostname(id);
    WiFi.setAutoReconnect(false);  // linkLoop() chooses which network to join

    ArduinoOTA.setHostname(id);
    ArduinoOTA.setPassword(settings::get().password);
    ArduinoOTA.onStart([] { Serial.println("[ota] start"); });
    ArduinoOTA.onEnd([] { Serial.println("[ota] done"); });
    ArduinoOTA.onError([](ota_error_t e) { Serial.printf("[ota] error %u\n", e); });

    offlineSinceMs = millis();
    Serial.printf("[net] device id %s\n", id);
    if (settings::get().networkCount == 0) startAp();
}

void loop() {
    const uint32_t now = millis();
    const Settings& s = settings::get();

    if (reloadPending) {
        reloadPending = false;
        if (link == Link::CONNECTED) {
            // Stay connected unless the current network was removed; linkLoop notices the drop.
            if (settings::findNetwork(WiFi.SSID().c_str()) < 0) WiFi.disconnect();
        } else {
            // Candidate indexes may be stale: start over with the new list right away.
            if (link == Link::CONNECTING) WiFi.disconnect();
            link = Link::IDLE;
            nextAttemptMs = 0;
        }
    }

    linkLoop(now);
    const bool conn = link == Link::CONNECTED;

    if (!apOn && !conn && (s.networkCount == 0 || now - offlineSinceMs >= SETUP_AP_AFTER_MS)) startAp();
    if (apOn && conn && s.networkCount > 0) closeApWhenDone(now);

    if (apOn) dns.processNextRequest();
    if (servicesStarted) {
        MDNS.update();
        ArduinoOTA.handle();
    }
}

const std::vector<ScanEntry>& scan() {
    const uint32_t start = millis();
    startScan();
    while (!collectScan() && millis() - start < SCAN_TIMEOUT_MS) {
        if (apOn) dns.processNextRequest();
        delay(20);  // yields to the Wi-Fi stack
    }
    return scanCache;
}

bool connected() { return link == Link::CONNECTED; }
bool setupApActive() { return apOn; }
const char* deviceId() { return id; }
IPAddress setupApIp() { return AP_IP; }

void reloadNetworks() { reloadPending = true; }

void openSetupAp() {
    if (apOn) return;
    startAp();
    connectedSinceMs = millis();  // linger time counts from now
}

void reloadPassword() { ArduinoOTA.setPassword(settings::get().password); }

void sendGravity(const Vec3& g) {
    if (!connected()) return;
    const Settings& s = settings::get();
    char msg[128];
    const int len = snprintf(msg, sizeof(msg), "{\"id\":\"%s\",\"g\":[%.3f,%.3f,%.3f]}", id, g.x, g.y, g.z);
    const int ok = s.serverHost[0] ? udp.beginPacket(s.serverHost, s.serverPort)
                                   : udp.beginPacket(WiFi.broadcastIP(), s.serverPort);
    if (!ok) return;
    udp.write(reinterpret_cast<const uint8_t*>(msg), len);
    udp.endPacket();
}

}  // namespace network
