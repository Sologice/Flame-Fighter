using System;
using System.IO.Ports;
using UnityEngine;

namespace FlameFighter.Input
{
    public class SerialReceive
    {
        [Header("Sensor Data")]
        public string[] newData = null;
        public bool isNewData = false;

        private SerialPort port;

        public void OpenPort(string portName, int baudRate)
        {
            port = new SerialPort(portName, baudRate){ReadTimeout = 50};

            try
            {
                port.Open();
            }
            catch (Exception e)
            {
                Debug.LogError("Could not open serial port: " + e.Message);
            }
        }

        public void ReadPort()
        {
            if (port != null && port.IsOpen)
            {
                try
                {
                    newData = port.ReadLine().Split(',');
                    isNewData = true;
                }
                catch (TimeoutException) { }
                catch (Exception e)
                {
                    Debug.LogWarning("Serial read error: " + e.Message);
                }
            }
        }

        public void ClosePort()
        {
            if (port != null && port.IsOpen)
            {
                port.Close();
            }
        }
    }
}