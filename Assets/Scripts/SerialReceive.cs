using System;
using System.Globalization;
using System.IO.Ports;
using UnityEngine;

public class SerialReceive : MonoBehaviour
{
    [Header("Serial Settings")]
    public string portName = "COM5";
    public int baudRate = 115200;

    [Header("Smoothing")]
    public float smoothSpeed = 10f;

    [Header("Live Sensor Data")]
    public Vector3 rawAcceleration;   // Raw integer counts (~ -256 to +256 at 1g)
    public Vector3 gForceAcceleration; // Converted to g-forces (-2g to +2g)

    // private SerialPort serialPort;

    void Start()
    {
        targetRotation = transform.rotation;
        serialPort = new SerialPort(portName, baudRate)
        {
            ReadTimeout = 10
        };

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

                if (values.Length == 2)
                {
                    float roll = float.Parse(values[0]);
                    float pitch = float.Parse(values[1]);

                    targetRotation = Quaternion.Euler(pitch, 0f, -roll);
                }
            }
            catch (TimeoutException) { }
            catch (Exception e)
            {
                Debug.LogWarning("Serial read error: " + e.Message);
            }
        }

        // Smoothly interpolate object rotation
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * smoothSpeed);
    }

    void OnApplicationQuit()
    {
        if (serialPort != null && serialPort.IsOpen)
        {
            serialPort.Close();
        }
    }
}
