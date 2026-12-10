#pragma once

#include "mpu6500.h"
#include "orientation.h"

// Live sensor state, written by the main loop and read by the web API.
namespace device_state {

extern bool sensorOk;
extern Vec3 accel;
extern Rotation rotation;

}  // namespace device_state
