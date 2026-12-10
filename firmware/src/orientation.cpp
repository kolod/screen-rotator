#include "orientation.h"

#include <math.h>

#include "config.h"

namespace {
float axis(const Vec3& v, uint8_t index) {
    switch (index) {
        case 0: return v.x;
        case 1: return v.y;
        default: return v.z;
    }
}
}  // namespace

Rotation OrientationDetector::classify(const Vec3& a) {
    const float sx = SCREEN_X_SIGN * axis(a, SCREEN_X_AXIS);
    const float sy = SCREEN_Y_SIGN * axis(a, SCREEN_Y_AXIS);

    if (sqrtf(sx * sx + sy * sy) < MIN_PLANE_G) return Rotation::UNKNOWN;

    // 0 deg when gravity points along -Y of the screen (screen upright).
    float angle = atan2f(sx, -sy) * 180.0f / static_cast<float>(M_PI);
    if (angle < 0) angle += 360.0f;
    lastAngle_ = angle;

    static constexpr Rotation kSteps[] = {Rotation::R0, Rotation::R90, Rotation::R180, Rotation::R270};
    for (int i = 0; i < 4; ++i) {
        float diff = fabsf(angle - i * 90.0f);
        if (diff > 180.0f) diff = 360.0f - diff;
        if (diff <= SNAP_TOLERANCE_DEG) return kSteps[i];
    }
    return Rotation::UNKNOWN;
}

bool OrientationDetector::update(const Vec3& accel, uint32_t nowMs) {
    const Rotation r = classify(accel);
    if (r != candidate_) {
        candidate_ = r;
        candidateSinceMs_ = nowMs;
        return false;
    }
    // Keep the last known rotation while the screen is flat or in between.
    if (r == Rotation::UNKNOWN || r == stable_) return false;
    if (nowMs - candidateSinceMs_ < STABLE_TIME_MS) return false;
    stable_ = r;
    return true;
}
