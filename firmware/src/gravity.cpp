#include "gravity.h"

#include <math.h>

#include "config.h"

float angleBetweenDeg(const Vec3& a, const Vec3& b) {
    const float la = sqrtf(a.x * a.x + a.y * a.y + a.z * a.z);
    const float lb = sqrtf(b.x * b.x + b.y * b.y + b.z * b.z);
    if (la < 1e-6f || lb < 1e-6f) return 0;
    float c = (a.x * b.x + a.y * b.y + a.z * b.z) / (la * lb);
    c = c > 1 ? 1 : (c < -1 ? -1 : c);
    return acosf(c) * 180.0f / static_cast<float>(M_PI);
}

bool GravityTracker::update(const Vec3& s, uint32_t nowMs) {
    if (!started_) {
        started_ = true;
        filtered_ = anchor_ = s;
        stillSinceMs_ = nowMs;
        return false;
    }

    filtered_.x += FILTER_ALPHA * (s.x - filtered_.x);
    filtered_.y += FILTER_ALPHA * (s.y - filtered_.y);
    filtered_.z += FILTER_ALPHA * (s.z - filtered_.z);

    if (angleBetweenDeg(filtered_, anchor_) > STILL_ANGLE_DEG) {
        anchor_ = filtered_;  // moving: restart the still period
        stillSinceMs_ = nowMs;
        return false;
    }
    if (nowMs - stillSinceMs_ < STILL_TIME_MS) return false;
    if (hasSettled_ && angleBetweenDeg(filtered_, settled_) <= REPORT_ANGLE_DEG) return false;

    settled_ = filtered_;
    hasSettled_ = true;
    return true;
}
