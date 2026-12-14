using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using HIDrogen.Imports;
using HIDrogen.LowLevel;
using UnityEngine;

namespace HIDrogen.Backend.USB
{
    using static libusb;

    internal struct UsbDeviceLocation
    {
        public byte bus;
        public byte port;
        public byte address;

        public int deviceId => (bus << 16) | (port << 8) | address;

        public UsbDeviceLocation(byte bus, byte port, byte address)
        {
            this.bus = bus;
            this.port = port;
            this.address = address;
        }

        public override string ToString() => $"{bus:X2}:{port:X2}:{address:X2}";
        public override int GetHashCode() => (bus, port, address).GetHashCode();
    }

    internal class UsbBackend : ICustomInputService
    {
        private static readonly IntPtr s_LogCallback = Marshal.GetFunctionPointerForDelegate<libusb_log_cb>(LogCallback);

        private libusb_context m_Context;

        private Thread m_DeviceThread;
        private EventWaitHandle m_ThreadStop = new EventWaitHandle(false, EventResetMode.ManualReset);

        private readonly Dictionary<UsbDeviceLocation, IDisposable> m_Devices = new Dictionary<UsbDeviceLocation, IDisposable>();
        private readonly Dictionary<UsbDeviceLocation, int> m_DeviceAttempts = new Dictionary<UsbDeviceLocation, int>();

        private readonly HashSet<UsbDeviceLocation> m_IgnoredDevices = new HashSet<UsbDeviceLocation>();

        // Cached collections to avoid repeat allocations
        private readonly HashSet<UsbDeviceLocation> m_PresentDevices = new HashSet<UsbDeviceLocation>();
        private readonly List<UsbDeviceLocation> m_RemovedDevices = new List<UsbDeviceLocation>();

        private bool m_Started = false;

        public UsbBackend()
        {
            var result = libusb_init(out m_Context);
            if (result != libusb_error.SUCCESS)
            {
                throw new Exception($"Failed to initialize libusb: {libusb_strerror(result)} (0x{result:X8})");
            }

            libusb_set_log_cb(m_Context, s_LogCallback, libusb_log_cb_mode.GLOBAL | libusb_log_cb_mode.CONTEXT);
        }

        public void Dispose()
        {
            if (m_Context == null)
            {
                return;
            }

            Stop();

            m_ThreadStop?.Dispose();
            m_ThreadStop = null;

            m_Context?.Dispose();
            m_Context = null;
        }

        public void Start()
        {
            if (!m_Started)
            {
                m_Started = true;

                m_DeviceThread = new Thread(DeviceThread) { IsBackground = true };
                m_DeviceThread.Start();
            }
        }

        public void LateStart()
        {
        }

        public void Stop()
        {
            if (m_Started)
            {
                m_Started = false;

                m_ThreadStop?.Set();

                m_DeviceThread?.Join();
                m_DeviceThread = null;

                foreach (var device in m_Devices.Values)
                {
                    device?.Dispose();
                }
                m_Devices.Clear();
            }
        }

        public void Update()
        {
        }

        private void DeviceThread()
        {
            while (!m_ThreadStop.WaitOne(1000))
            {
                PollDevices();
            }
        }

        private void PollDevices()
        {
            m_PresentDevices.Clear();
            m_RemovedDevices.Clear();

            var result = libusb_get_device_list(m_Context, out var list);
            if (!libusb_checkerror(result, "Failed to get USB device list"))
            {
                return;
            }

            // Check for new devices
            foreach (var deviceHandle in list)
            {
                var device = new libusb_temp_device(deviceHandle, ownsHandle: false);
                var location = new UsbDeviceLocation(
                    libusb_get_bus_number(device),
                    libusb_get_port_number(device),
                    libusb_get_device_address(device)
                );

                if (m_IgnoredDevices.Contains(location))
                {
                    continue;
                }

                if (!m_Devices.ContainsKey(location))
                {
                    ProbeDevice(device, location);
                }

                m_PresentDevices.Add(location);
            }

            // Check to see if any devices have been removed
            foreach (var location in m_Devices.Keys)
            {
                if (!m_PresentDevices.Contains(location))
                {
                    m_RemovedDevices.Add(location);
                }
            }

            // The actual removal must happen as a second step, as trying to
            // modify a collection while enumerating it will result in problems
            foreach (var removed in m_RemovedDevices)
            {
                Logging.Verbose($"Removing disconnected device at location {removed}");
                RemoveDevice(removed);
            }
        }

        private void ProbeDevice(
            in libusb_temp_device device,
            in UsbDeviceLocation location
        )
        {
            var result = libusb_get_device_descriptor(device, out var descriptor);
            if (!libusb_checkerror(result, "Failed to get USB device descriptor"))
            {
                OnProbeFailure(location);
                return;
            }

            bool success = false;
            libusb_device_handle handle = null;
            try
            {
                result = libusb_open(device, out handle);
                if (result == libusb_error.NOT_SUPPORTED || result == libusb_error.NOT_FOUND || result == libusb_error.ACCESS)
                {
                    m_IgnoredDevices.Add(location);
                    return;
                }
                else if (result != libusb_error.SUCCESS)
                {
                    libusb_logerror(result, $"Failed to open USB device (location {location}, hardware IDs: {descriptor.idVendor:X4}:{descriptor.idProduct:X4})");
                    OnProbeFailure(location);
                    return;
                }

                if (Xbox360Receiver.Probe(device, handle, descriptor, out var receiver))
                {
                    Logging.Verbose($"Found Xbox 360 receiver. Location: {location}, hardware IDs: {descriptor.idVendor:X4}:{descriptor.idProduct:X4}");
                    AddDevice(location, receiver);
                    success = true;
                    return;
                }

                m_IgnoredDevices.Add(location);
            }
            catch (Exception ex)
            {
                Logging.Exception($"Failed to probe USB device! Location {location}, hardware IDs: {descriptor.idVendor:X4}:{descriptor.idProduct:X4}", ex);
                OnProbeFailure(location);
            }
            finally
            {
                if (!success)
                {
                    handle?.Dispose();
                }
            }
        }

        private void AddDevice(in UsbDeviceLocation location, IDisposable device)
        {
            m_Devices.Add(location, device);
        }

        private void RemoveDevice(in UsbDeviceLocation location)
        {
            if (m_Devices.TryGetValue(location, out var device))
            {
                device.Dispose();
                m_Devices.Remove(location);
            }
        }

        private void OnProbeFailure(in UsbDeviceLocation location)
        {
            if (!m_DeviceAttempts.TryGetValue(location, out int attempts))
            {
                attempts = 0;
            }

            m_DeviceAttempts[location] = ++attempts;

            if (attempts >= 3)
            {
                Logging.Verbose($"Failed too many times to probe device at location {location}, ignoring it.");
                m_IgnoredDevices.Add(location);
            }
        }

        [AOT.MonoPInvokeCallback(typeof(libusb_log_cb))]
        private static void LogCallback(
            IntPtr _ctx, // libusb_context*
            libusb_log_level level,
            IntPtr _str // const char*
        )
        {
            var str = UTF8String.FromPtr(_str, false);
            switch (level)
            {
                case libusb_log_level.ERROR:
                {
                    Debug.LogError($"[libusb] {str.ToString()}");
                    break;
                }
                case libusb_log_level.WARNING:
                {
                    Debug.LogWarning($"[libusb] {str.ToString()}");
                    break;
                }
#if HIDROGEN_VERBOSE_LOGGING
                case libusb_log_level.INFO:
                // too much info lol
                // case libusb_log_level.DEBUG:
#endif
                {
                    Debug.Log($"[libusb] {str.ToString()}");
                    break;
                }
            }
        }
    }
}
