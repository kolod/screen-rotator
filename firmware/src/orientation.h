#pragma once

#include <stdint.h>

#include "mpu6500.h"

// Screen rotation in degrees: 0, 90, 180, 270. UNKNOWN when the screen lies
// flat or sits between two positions.
enum class Rotation : int16_t { R0 = 0, R90 = 90, R180 = 180, R270 = 270, UNKNOWN = -1 };

// Turns accelerometer samples into a debounced screen rotation.
class OrientationDetector {
public:
    // Feeds one sample. Returns true when the stable rotation changed.
    bool update(const Vec3& accel, uint32_t nowMs);

    Rotation current() const { return stable_; }

    // Last raw angle of gravity in the screen plane, degrees, for debugging.
    float lastAngle() const { return lastAngle_; }

private:
    Rotation classify(const Vec3& accel);

    Rotation stable_ = Rotation::UNKNOWN;
    Rotation candidate_ = Rotation::UNKNOWN;
    uint32_t candidateSinceMs_ = 0;
    float lastAngle_ = 0;
};
