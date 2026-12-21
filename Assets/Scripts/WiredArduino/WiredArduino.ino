#include <Wire.h>

const int ADXL345 = 0x53;
float rawX, rawY, rawZ;

void setup()
{
  Serial.begin(115200);
  Wire.begin();
  
  Wire.beginTransmission(ADXL345);
  Wire.write(0x2D);
  Wire.write(8);
  Wire.endTransmission();
  delay(10);
}

void loop()
{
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

  delay(50);
}
