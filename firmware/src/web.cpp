#include "web.h"

#include <ArduinoJson.h>
#include <ESP8266WebServer.h>
#include <ESP8266WiFi.h>

#include "config.h"
#include "device_state.h"
#include "network.h"
#include "portal_html.h"
#include "settings.h"

namespace web {
namespace {
ESP8266WebServer server(80);
uint32_t restartAtMs = 0;

void sendJson(int code, const JsonDocument& doc) {
    String body;
    serializeJson(doc, body);
    server.send(code, "application/json", body);
}

void sendError(int code, const char* message) {
    JsonDocument doc;
    doc["error"] = message;
    sendJson(code, doc);
}

void sendOk() { server.send(200, "application/json", "{\"ok\":true}"); }

// Returns false (and asks the browser for credentials) when a device
// password is set and the request does not carry it.
bool authorized() {
    const char* password = settings::get().password;
    if (!password[0] || server.authenticate(WEB_USER, password)) return true;
    server.requestAuthentication(BASIC_AUTH, network::deviceId());
    return false;
}

bool readBody(JsonDocument& doc) {
    if (deserializeJson(doc, server.arg("plain")) != DeserializationError::Ok || !doc.is<JsonObject>()) {
        sendError(400, "invalid JSON");
        return false;
    }
    return true;
}

bool saveOrFail() {
    if (settings::save()) return true;
    sendError(500, "flash write failed");
    return false;
}

void handlePage() {
    if (!authorized()) return;
    server.sendHeader("Content-Encoding", "gzip");
    server.sendHeader("Cache-Control", "no-cache");
    server.send_P(200, "text/html", reinterpret_cast<PGM_P>(PORTAL_HTML_GZ), PORTAL_HTML_GZ_LEN);
}

void handleStatus() {
    if (!authorized()) return;
    const Settings& s = settings::get();
    JsonDocument doc;
    doc["id"] = network::deviceId();
    doc["version"] = FW_VERSION;
    doc["rotation"] = static_cast<int>(device_state::rotation);
    doc["sensorOk"] = device_state::sensorOk;
    JsonObject accel = doc["accel"].to<JsonObject>();
    accel["x"] = serialized(String(device_state::accel.x, 2));
    accel["y"] = serialized(String(device_state::accel.y, 2));
    accel["z"] = serialized(String(device_state::accel.z, 2));
    JsonObject wifi = doc["wifi"].to<JsonObject>();
    const bool conn = network::connected();
    wifi["ssid"] = conn ? WiFi.SSID() : String();
    wifi["connected"] = conn;
    wifi["ip"] = conn ? WiFi.localIP().toString() : String();
    wifi["rssi"] = conn ? WiFi.RSSI() : 0;
    wifi["setupAp"] = network::setupApActive();
    JsonObject srv = doc["server"].to<JsonObject>();
    srv["host"] = s.serverHost;
    srv["port"] = s.serverPort;
    srv["name"] = s.deviceName;
    srv["registered"] = false;  // registration with the PC app is not implemented yet
    doc["passwordSet"] = s.password[0] != '\0';
    sendJson(200, doc);
}

void handleScan() {
    if (!authorized()) return;
    JsonDocument doc;
    JsonArray list = doc.to<JsonArray>();
    for (const network::ScanEntry& e : network::scan()) {  // blocks for a few seconds
        JsonObject item = list.add<JsonObject>();
        item["ssid"] = e.ssid;
        item["rssi"] = e.rssi;
        item["secure"] = e.secure;
    }
    sendJson(200, doc);
}

void handleListNetworks() {
    if (!authorized()) return;
    const Settings& s = settings::get();
    JsonDocument doc;
    JsonArray list = doc.to<JsonArray>();
    for (int i = 0; i < s.networkCount; ++i) list.add<JsonObject>()["ssid"] = s.networks[i].ssid;
    sendJson(200, doc);
}

void handlePutNetwork() {
    if (!authorized()) return;
    JsonDocument doc;
    if (!readBody(doc)) return;
    const char* ssid = doc["ssid"] | "";
    const char* password = doc["password"] | "";
    const size_t ssidLen = strlen(ssid), passLen = strlen(password);
    if (ssidLen < 1 || ssidLen > 32) return sendError(400, "SSID must be 1-32 characters");
    if (passLen != 0 && (passLen < 8 || passLen > 64)) return sendError(400, "password must be empty or 8-64 characters");
    if (!settings::putNetwork(ssid, password)) return sendError(409, "the network list is full");
    if (!saveOrFail()) return;
    network::reloadNetworks();
    sendOk();
}

void handleDeleteNetwork() {
    if (!authorized()) return;
    if (!settings::removeNetwork(server.arg("ssid").c_str())) return sendError(404, "unknown network");
    if (!saveOrFail()) return;
    network::reloadNetworks();
    sendOk();
}

void handleServer() {
    if (!authorized()) return;
    JsonDocument doc;
    if (!readBody(doc)) return;
    const char* name = doc["name"] | "";
    const char* host = doc["host"] | "";
    const int port = doc["port"] | static_cast<int>(DEFAULT_SERVER_PORT);
    Settings& s = settings::get();
    if (strlen(name) >= sizeof(s.deviceName)) return sendError(400, "name is too long");
    if (strlen(host) >= sizeof(s.serverHost)) return sendError(400, "host is too long");
    if (port < 1 || port > 65535) return sendError(400, "invalid port");
    strcpy(s.deviceName, name);
    strcpy(s.serverHost, host);
    s.serverPort = static_cast<uint16_t>(port);
    if (!saveOrFail()) return;
    sendOk();
}

void handlePassword() {
    if (!authorized()) return;
    JsonDocument doc;
    if (!readBody(doc)) return;
    const char* password = doc["password"] | "";
    const size_t len = strlen(password);
    if (len < 8 || len > 64) return sendError(400, "password must be 8-64 characters");
    strcpy(settings::get().password, password);
    if (!saveOrFail()) return;
    network::reloadPassword();
    sendOk();
}

void handleFactoryReset() {
    if (!authorized()) return;
    settings::factoryReset();
    sendOk();
    restartAtMs = millis() + 500;  // let the response go out first
}

// Captive portal: phones and laptops probe a known URL right after joining
// the setup AP. Redirecting every unknown host to our page makes them open it.
void handleNotFound() {
    const String host = server.hostHeader();
    const String apIp = network::setupApIp().toString();
    if (network::setupApActive() && host != apIp && host != String(network::deviceId()) + ".local") {
        server.sendHeader("Location", "http://" + apIp + "/", true);
        server.send(302, "text/plain", "");
        return;
    }
    if (server.uri().startsWith("/api/")) return sendError(404, "not found");
    server.send(404, "text/plain", "not found");
}
}  // namespace

void begin() {
    server.on("/", HTTP_GET, handlePage);
    server.on("/api/status", HTTP_GET, handleStatus);
    server.on("/api/networks", HTTP_GET, handleScan);
    server.on("/api/wifi", HTTP_GET, handleListNetworks);
    server.on("/api/wifi", HTTP_POST, handlePutNetwork);
    server.on("/api/wifi", HTTP_DELETE, handleDeleteNetwork);
    server.on("/api/server", HTTP_POST, handleServer);
    server.on("/api/password", HTTP_POST, handlePassword);
    server.on("/api/factory-reset", HTTP_POST, handleFactoryReset);
    server.onNotFound(handleNotFound);
    server.begin();
    Serial.println("[web] server started on port 80");
}

void loop() {
    server.handleClient();
    if (restartAtMs && static_cast<int32_t>(millis() - restartAtMs) >= 0) {
        Serial.println("[web] restarting");
        ESP.restart();
    }
}

}  // namespace web
