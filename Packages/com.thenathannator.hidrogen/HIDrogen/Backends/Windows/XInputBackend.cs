#if UNITY_STANDALONE_WIN
using System;
using HIDrogen.Devices.LowLevel;
using HIDrogen.Imports.Windows;
using UnityEngine;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;

namespace HIDrogen.Backend.Windows
{
    internal partial class XInputBackend : ICustomInputService
    {
        private const double kRefreshPeriod = 1.0;
        private double m_LastRefreshTime;

        private readonly XInput m_XInput;

        private readonly int[] m_BackendIds = new int[XInput.MaxCount];

        public XInputBackend()
        {
            m_XInput = new XInput();
        }

        public void Dispose()
        {
            m_XInput.Dispose();
        }

        public void Start()
        {
            CheckForNewDevices();
        }

        public void LateStart()
        {
        }

        public void Stop()
        {
            for (int i = 0; i < m_BackendIds.Length; i++)
            {
                m_BackendIds[i] = BackendDeviceManager.InvalidId;
            }
        }

        public void Update()
        {
            double currentTime = InputState.currentTime;
            if (Math.Abs(currentTime - m_LastRefreshTime) >= kRefreshPeriod)
            {
                m_LastRefreshTime = currentTime;
                CheckForNewDevices();
            }
        }

        private void CheckForNewDevices()
        {
            for (uint userIndex = 0; userIndex < XInput.MaxCount; userIndex++)
            {
                var result = m_XInput.GetCapabilities(userIndex, XInputCapabilityRequest.Gamepad, out var capabilities);
                if (result == Win32Error.ERROR_SUCCESS)
                {
                    AddDevice(userIndex, capabilities);
                }
                else
                {
                    if (result != Win32Error.ERROR_DEVICE_NOT_CONNECTED)
                    {
                        Logging.Error($"Failed to get capabilities for XInput user index {userIndex}: 0x{(int)result:X8}");
                    }

                    RemoveDevice(userIndex);
                }
            }
        }

        private void AddDevice(uint userIndex, in XInputCapabilities capabilities)
        {
            if (m_BackendIds[userIndex] != BackendDeviceManager.InvalidId)
            {
                return;
            }

            if (capabilities.type != XInputDeviceType.Gamepad)
            {
                Logging.Error($"Unrecognized XInput device type {capabilities.type} on user index {userIndex}!");
                return;
            }

            // Ignore gamepads, as those will already be handled by the native backend
            if (capabilities.subType == XInputDeviceSubType.Gamepad)
            {
                return;
            }

            var description = new InputDeviceDescription()
            {
                interfaceName = XInputDefinitions.InterfaceName,
                capabilities = JsonUtility.ToJson(new XInputDescriptionCapabilities()
                {
                    userIndex = userIndex,
                    type = capabilities.type,
                    subType = capabilities.subType,
                    flags = capabilities.flags,
                    gamepad = capabilities.gamepad,
                    vibration = capabilities.vibration,
                }),
            };

            var backendDevice = new XInputBackendDevice(m_XInput, userIndex);
            m_BackendIds[userIndex] = BackendDeviceManager.QueueDeviceAdd(backendDevice, description);
        }

        private void RemoveDevice(uint userIndex)
        {
            if (m_BackendIds[userIndex] != BackendDeviceManager.InvalidId)
            {
                BackendDeviceManager.QueueDeviceRemove(m_BackendIds[userIndex]);
                m_BackendIds[userIndex] = BackendDeviceManager.InvalidId;
            }
        }
    }
}
#endif
