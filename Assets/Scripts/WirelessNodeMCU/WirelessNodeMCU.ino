#include <Wire.h>

const int ADXL345 = 0x53; // I2C address when SDO is grounded
float X_out, Y_out, Z_out;

void setup()
{
  Serial.begin(115200);
  Wire.begin();
  
  // Enable measurement mode (set bit D3 of POWER_CTL register 0x2D)
  Wire.beginTransmission(ADXL345);
  Wire.write(0x2D);
  Wire.write(8);
  Wire.endTransmission();
  delay(10);
}

void loop()
{
  // Request 6 bytes starting from DATAX0 register (0x32)
  Wire.beginTransmission(ADXL345);
  Wire.write(0x32);
  Wire.endTransmission(false);
  Wire.requestFrom(ADXL345, 6, true);

  rawX = Wire.read() | (Wire.read() << 8);
  rawY = Wire.read() | (Wire.read() << 8);
  rawZ = Wire.read() | (Wire.read() << 8);

  Serial.print(rawX);
  Serial.print(",");
  Serial.print(rawY);
  Serial.print(",");
  Serial.println(rawZ);

  delay(20);
}
