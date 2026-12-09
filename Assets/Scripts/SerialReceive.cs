using System;
using System.IO.Ports;
using UnityEngine;

public class SerialReceive : MonoBehaviour
{
    [Header("Serial Settings")]
    public string portName = "COM5";
    public int baudRate = 115200;

    [Header("Live Sensor Data")]
    public Vector3 rawAcceleration;   // Raw integer counts (~ -256 to +256 at 1g)
    public Vector3 gForceAcceleration; // Converted to g-forces (-2g to +2g)

    private SerialPort serialPort;

    void Start()
    {
        serialPort = new SerialPort(portName, baudRate){ReadTimeout = 20};

        try
        {
            serialPort.Open();
        }
        catch (Exception e)
        {
            Debug.LogError("Could not open serial port: " + e.Message);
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

                    rawAcceleration = new Vector3(x, y, z);
                    gForceAcceleration = rawAcceleration / 256f;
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
        }
    }
}
