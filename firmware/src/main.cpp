#include <Arduino.h>
#include <Wire.h>

#include "config.h"
#include "device_state.h"
#include "mpu6500.h"
#include "gravity.h"
#include "network.h"
#include "settings.h"
#include "web.h"

namespace device_state {
bool sensorOk = false;
Vec3 accel = {0, 0, 0};
bool still = false;
}  // namespace device_state

namespace {
Mpu6500 mpu(MPU_I2C_ADDR);
GravityTracker tracker;
uint32_t lastSampleMs = 0;
uint32_t lastHeartbeatMs = 0;
uint32_t lastDebugMs = 0;
String serialLine;

void initSensor() {
    device_state::sensorOk = mpu.begin();
    if (device_state::sensorOk) {
        Serial.println("[mpu] MPU-6500 ready");
    } else {
        Serial.printf("[mpu] not found (WHO_AM_I=0x%02X), retrying\n", mpu.whoAmI());
    }
}

void sensorLoop(uint32_t now) {
    if (!device_state::sensorOk) {
        if (now - lastSampleMs >= 2000) {
            lastSampleMs = now;
            initSensor();
        }
        return;
    }
    if (now - lastSampleMs < SAMPLE_PERIOD_MS) return;
    lastSampleMs = now;

    Vec3 a;
    if (!mpu.readAccel(a)) {
        Serial.println("[mpu] read failed");
        device_state::sensorOk = false;
        return;
    }
    device_state::accel = a;

    if (tracker.update(a, now)) {
        const Vec3& g = tracker.settled();
        Serial.printf("[grav] x=%+.3f y=%+.3f z=%+.3f\n", g.x, g.y, g.z);
        network::sendGravity(g);
        lastHeartbeatMs = now;
    }
    device_state::still = tracker.isStill(now);

    if (now - lastDebugMs >= 5000) {
        lastDebugMs = now;
        const Vec3& f = tracker.filtered();
        Serial.printf("[mpu] x=%+.2f y=%+.2f z=%+.2f %s\n", f.x, f.y, f.z, device_state::still ? "still" : "moving");
    }
}

// Serial commands, one per line:
//   factory-reset  erase settings (networks, password) and restart
//   restart        restart the device
//   setup-ap       open the setup access point
void serialLoop() {
    while (Serial.available()) {
        const char c = static_cast<char>(Serial.read());
        if (c != '\n' && c != '\r') {
            if (serialLine.length() < 32) serialLine += c;
            continue;
        }
        serialLine.trim();
        if (serialLine == "factory-reset") {
            Serial.println("[cmd] factory reset");
            settings::factoryReset();
            ESP.restart();
        } else if (serialLine == "setup-ap") {
            network::openSetupAp();
        } else if (serialLine == "restart") {
            ESP.restart();
        } else if (serialLine.length()) {
            Serial.printf("[cmd] unknown: %s (try factory-reset, restart, setup-ap)\n", serialLine.c_str());
        }
        serialLine = "";
    }
}
}  // namespace

void setup() {
    Serial.begin(115200);
    Serial.println();
    Serial.printf("[boot] screen-rotator %s\n", FW_VERSION);

    settings::begin();

    // The ESP8266 core enables the internal pull-ups on SDA/SCL; the board
    // has no external ones.
    Wire.begin(PIN_I2C_SDA, PIN_I2C_SCL);
    Wire.setClock(I2C_CLOCK_HZ);
    pinMode(PIN_MPU_INT, INPUT);
    initSensor();

    network::begin();
    web::begin();
}

void loop() {
    const uint32_t now = millis();

    serialLoop();
    network::loop();
    web::loop();
    sensorLoop(now);

    // Repeat the last settled vector so the PC app sees the device as online
    // and picks up its position after a restart. Not while moving: every message
    // is a position at rest, which the PC app relies on when calibrating.
    if (tracker.hasSettled() && device_state::still && now - lastHeartbeatMs >= HEARTBEAT_PERIOD_MS) {
        lastHeartbeatMs = now;
        network::sendGravity(tracker.settled());
    }
}
