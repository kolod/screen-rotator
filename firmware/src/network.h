#pragma once

#include <stdint.h>

// Wi-Fi station, mDNS, OTA updates and the UDP orientation broadcast.
namespace network {

void begin();
void loop();
bool connected();

// Broadcasts {"rotation":<deg>} to the local network on UDP_PORT.
void sendRotation(int16_t degrees);

}  // namespace network
