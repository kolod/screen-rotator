#include <Arduino.h>
#include <Wire.h>

#include "config.h"
#include "mpu6500.h"
#include "network.h"
#include "orientation.h"

namespace {
Mpu6500 mpu(MPU_I2C_ADDR);
OrientationDetector detector;
bool mpuReady = false;
uint32_t lastSampleMs = 0;
uint32_t lastHeartbeatMs = 0;
uint32_t lastDebugMs = 0;

void initSensor() {
    mpuReady = mpu.begin();
    if (mpuReady) {
        Serial.println("[mpu] MPU-6500 ready");
    } else {
        Serial.printf("[mpu] not found (WHO_AM_I=0x%02X), retrying\n", mpu.whoAmI());
    }
}
}  // namespace

void setup() {
    Serial.begin(115200);
    Serial.println();
    Serial.println("[boot] screen-rotator");

    // The ESP8266 core enables the internal pull-ups on SDA/SCL; the board
    // has no external ones.
    Wire.begin(PIN_I2C_SDA, PIN_I2C_SCL);
    Wire.setClock(I2C_CLOCK_HZ);
    pinMode(PIN_MPU_INT, INPUT);

    initSensor();
    network::begin();
}

void loop() {
    network::loop();

    const uint32_t now = millis();

    if (!mpuReady) {
        if (now - lastSampleMs >= 2000) {
            lastSampleMs = now;
            initSensor();
        }
        return;
    }

    if (now - lastSampleMs >= SAMPLE_PERIOD_MS) {
        lastSampleMs = now;
        Vec3 a;
        if (!mpu.readAccel(a)) {
            Serial.println("[mpu] read failed");
            mpuReady = false;
            return;
        }

        if (detector.update(a, now)) {
            const int16_t deg = static_cast<int16_t>(detector.current());
            Serial.printf("[rot] %d\n", deg);
            network::sendRotation(deg);
            lastHeartbeatMs = now;
        }

        // Raw data once a second: use it to confirm the axis mapping in config.h.
        if (now - lastDebugMs >= 1000) {
            lastDebugMs = now;
            Serial.printf("[mpu] x=%+.2f y=%+.2f z=%+.2f angle=%.0f\n", a.x, a.y, a.z,
                          detector.lastAngle());
        }
    }

    if (detector.current() != Rotation::UNKNOWN && now - lastHeartbeatMs >= HEARTBEAT_PERIOD_MS) {
        lastHeartbeatMs = now;
        network::sendRotation(static_cast<int16_t>(detector.current()));
    }
}
