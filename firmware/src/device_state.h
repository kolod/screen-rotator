#pragma once

#include "mpu6500.h"

// Live sensor state, written by the main loop and read by the web API.
namespace device_state {

extern bool sensorOk;
extern Vec3 accel;
extern bool still;  // no movement for a moment

}  // namespace device_state
