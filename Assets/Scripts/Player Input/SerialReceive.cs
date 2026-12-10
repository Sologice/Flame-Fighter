using System;
using System.IO.Ports;
using UnityEngine;

namespace FlameFighter.Input
{
    public class SerialReceive : MonoBehaviour
    {
        [Header("Serial Settings")]
        public string portName = "COM4";
        public int baudRate = 115200;

        [Header("Sensor Data")]
        public bool isConnected;
        public Vector3 rawAccel;    // Raw integer (~ -256 to +256 at 1g)
        public Vector3 cleanAccel;  // Converted to gravity (~ -9.81 to 9.81 at 1g)

        private SerialPort serialPort;

        void Start()
        {
            serialPort = new SerialPort(portName, baudRate){ReadTimeout = 50};

            try
            {
                serialPort.Open();
                isConnected = true;
            }
            catch (Exception e)
            {
                Debug.LogError("Could not open serial port: " + e.Message);
                isConnected = false;
            }
        }

        void Update()
        {
            if (serialPort != null && serialPort.IsOpen)
            {
                try
                {
                    string data = serialPort.ReadLine();
                    string[] values = data.Split(',');

                    if (values.Length == 3)
                    {
                        float x = float.Parse(values[0]);
                        float y = float.Parse(values[1]);
                        float z = float.Parse(values[2]);

                        rawAccel = new Vector3(x, y, z);
                        cleanAccel = rawAccel / 256f;
                    }
                }
                catch (TimeoutException) { }
                catch (Exception e)
                {
                    Debug.LogWarning("Serial read error: " + e.Message);
                }
            }
        }

        void OnApplicationQuit()
        {
            if (serialPort != null && serialPort.IsOpen)
            {
                serialPort.Close();
                isConnected = false;
            }
        }
    }
}