#pragma once

#include <Arduino.h>
#include <Wire.h>

struct Vec3 {
    float x, y, z;
};

// Minimal register-level MPU-6500 driver (I2C, accelerometer only).
class Mpu6500 {
public:
    explicit Mpu6500(uint8_t address, TwoWire& wire = Wire) : addr_(address), wire_(wire) {}

    // Resets and configures the sensor. Returns false if it does not answer
    // or WHO_AM_I is not 0x70.
    bool begin();

    // Reads acceleration in g. Returns false on I2C error.
    bool readAccel(Vec3& out);

    uint8_t whoAmI();

private:
    bool writeReg(uint8_t reg, uint8_t value);
    bool readRegs(uint8_t reg, uint8_t* buf, size_t len);

    uint8_t addr_;
    TwoWire& wire_;
};
