#pragma once

#include <stdint.h>

#include "config.h"
#include "mpu6500.h"

// Filters accelerometer samples and decides when to report the gravity vector:
// only once the device has been still for a moment, and only when the vector
// moved noticeably since the last report. While the monitor is being turned
// nothing is sent; when it stops, the new vector goes out right away.
class GravityTracker {
public:
    // Feeds one sample. Returns true when settled() should be reported now.
    bool update(const Vec3& sample, uint32_t nowMs);

    const Vec3& filtered() const { return filtered_; }
    const Vec3& settled() const { return settled_; }
    bool hasSettled() const { return hasSettled_; }
    bool isStill(uint32_t nowMs) const { return nowMs - stillSinceMs_ >= STILL_TIME_MS; }

private:
    bool started_ = false;
    bool hasSettled_ = false;
    Vec3 filtered_ = {0, 0, 0};
    Vec3 anchor_ = {0, 0, 0};    // where the current still period started
    Vec3 settled_ = {0, 0, 0};   // last reported vector
    uint32_t stillSinceMs_ = 0;
};

// Angle between two vectors in degrees (0 when either is zero).
float angleBetweenDeg(const Vec3& a, const Vec3& b);
