#include "mpu6500.h"

namespace {
constexpr uint8_t REG_SMPLRT_DIV = 0x19;
constexpr uint8_t REG_CONFIG = 0x1A;
constexpr uint8_t REG_ACCEL_CONFIG = 0x1C;
constexpr uint8_t REG_ACCEL_CONFIG2 = 0x1D;
constexpr uint8_t REG_INT_PIN_CFG = 0x37;
constexpr uint8_t REG_INT_ENABLE = 0x38;
constexpr uint8_t REG_ACCEL_XOUT_H = 0x3B;
constexpr uint8_t REG_PWR_MGMT_1 = 0x6B;
constexpr uint8_t REG_PWR_MGMT_2 = 0x6C;
constexpr uint8_t REG_WHO_AM_I = 0x75;

constexpr uint8_t WHO_AM_I_MPU6500 = 0x70;
constexpr float ACCEL_LSB_PER_G = 16384.0f;  // +-2 g range
}  // namespace

bool Mpu6500::begin() {
    if (whoAmI() != WHO_AM_I_MPU6500) return false;

    if (!writeReg(REG_PWR_MGMT_1, 0x80)) return false;  // device reset
    delay(100);
    if (!writeReg(REG_PWR_MGMT_1, 0x01)) return false;  // wake, auto-select clock
    delay(10);

    bool ok = true;
    ok &= writeReg(REG_PWR_MGMT_2, 0x07);     // accel on, gyro X/Y/Z off
    ok &= writeReg(REG_CONFIG, 0x00);
    ok &= writeReg(REG_ACCEL_CONFIG, 0x00);   // +-2 g
    ok &= writeReg(REG_ACCEL_CONFIG2, 0x05);  // accel DLPF ~10 Hz
    ok &= writeReg(REG_SMPLRT_DIV, 19);       // 1 kHz / (1 + 19) = 50 Hz
    ok &= writeReg(REG_INT_PIN_CFG, 0x00);    // INT active high, push-pull, 50 us pulse
    ok &= writeReg(REG_INT_ENABLE, 0x00);     // interrupts off for now (polling)
    return ok;
}

bool Mpu6500::readAccel(Vec3& out) {
    uint8_t buf[6];
    if (!readRegs(REG_ACCEL_XOUT_H, buf, sizeof(buf))) return false;
    auto raw = [&](int i) { return static_cast<int16_t>((buf[i] << 8) | buf[i + 1]); };
    out.x = raw(0) / ACCEL_LSB_PER_G;
    out.y = raw(2) / ACCEL_LSB_PER_G;
    out.z = raw(4) / ACCEL_LSB_PER_G;
    return true;
}

uint8_t Mpu6500::whoAmI() {
    uint8_t id = 0;
    readRegs(REG_WHO_AM_I, &id, 1);
    return id;
}

bool Mpu6500::writeReg(uint8_t reg, uint8_t value) {
    wire_.beginTransmission(addr_);
    wire_.write(reg);
    wire_.write(value);
    return wire_.endTransmission() == 0;
}

bool Mpu6500::readRegs(uint8_t reg, uint8_t* buf, size_t len) {
    wire_.beginTransmission(addr_);
    wire_.write(reg);
    if (wire_.endTransmission(false) != 0) return false;
    if (wire_.requestFrom(addr_, static_cast<uint8_t>(len)) != len) return false;
    for (size_t i = 0; i < len; ++i) buf[i] = wire_.read();
    return true;
}
