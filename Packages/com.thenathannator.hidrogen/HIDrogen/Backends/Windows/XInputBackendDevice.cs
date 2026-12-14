#if UNITY_STANDALONE_WIN
using System.Threading;
using HIDrogen.Devices.LowLevel;
using HIDrogen.Imports.Windows;
using UnityEngine.InputSystem.LowLevel;

namespace HIDrogen.Backend.Windows
{
    internal class XInputBackendDevice : IBackendDevice
    {
        private readonly XInputBackend m_Backend;
        private readonly XInput m_XInput;

        private readonly uint m_UserIndex;

        private int m_BackendDeviceId;

        private Thread m_ReadThread;
        private EventWaitHandle m_ThreadStop = new EventWaitHandle(false, EventResetMode.ManualReset);

        public XInputBackendDevice(XInput xinput, uint userIndex)
        {
            m_XInput = xinput;
            m_UserIndex = userIndex;
        }

        public void Dispose()
        {
            StopThread();

            m_ThreadStop?.Dispose();
            m_ThreadStop = null;
        }

        public void OnAdded(int backendDeviceId)
        {
            m_BackendDeviceId = backendDeviceId;
            StartThread();
        }

        public void OnRemoved()
        {
            StopThread();
            m_BackendDeviceId = 0;
        }

        private void StartThread()
        {
            m_ThreadStop?.Reset();

            m_ReadThread = new Thread(ReadThread) { IsBackground = true };
            m_ReadThread.Start();
        }

        private void StopThread()
        {
            m_ThreadStop?.Set();

            if (m_ReadThread != null && m_ReadThread.IsAlive)
            {
                m_ReadThread?.Join();
                m_ReadThread = null;
            }
        }

        private void ReadThread()
        {
            var lastError = Win32Error.ERROR_SUCCESS;
            uint lastPacketNumber = 0;
            while (!m_ThreadStop.WaitOne(1))
            {
                var result = m_XInput.GetState(m_UserIndex, out var state);
                if (result != Win32Error.ERROR_SUCCESS)
                {
                    if (result != Win32Error.ERROR_DEVICE_NOT_CONNECTED && result != lastError)
                    {
                        Logging.Error($"Failed to get state for XInput user index {m_UserIndex}: 0x{(int)result:X8}");
                        lastError = result;
                    }
                    continue;
                }

                if (state.packetNumber == lastPacketNumber)
                {
                    continue;
                }

                lastPacketNumber = state.packetNumber;
                BackendDeviceManager.QueueStateEvent(m_BackendDeviceId, ref state.gamepad);
            }
        }

        private unsafe long SetState(DualMotorRumbleCommand* rumble)
        {
            var vibration = new XInputVibration()
            {
                leftMotor = (ushort)(rumble->lowFrequencyMotorSpeed * ushort.MaxValue),
                rightMotor = (ushort)(rumble->highFrequencyMotorSpeed * ushort.MaxValue),
            };

            var result = m_XInput.SetState(m_UserIndex, vibration);
            if (result != 0)
            {
                Logging.Error($"Failed to set state for XInput user index {m_UserIndex}: 0x{(int)result:X8}");
                return InputDeviceCommand.GenericFailure;
            }

            return InputDeviceCommand.GenericSuccess;
        }

        public unsafe long ExecuteCommand(InputDeviceCommand* command)
        {
            // TODO
            // System commands
            // if (command->type == EnableDeviceCommand.Type)
            //     return Enable(command);
            // if (command->type == DisableDeviceCommand.Type)
            //     return Disable(command);
            // if (command->type == QueryEnabledStateCommand.Type)
            //     return IsEnabled(command);
            // if (command->type == RequestSyncCommand.Type)
            //     return SyncState(command);
            // if (command->type == RequestResetCommand.Type)
            //     return ResetState(command);
            // if (command->type == QueryCanRunInBackground.Type)
            //     return CanRunInBackground(command);

            // Reports
            if (command->type == DualMotorRumbleCommand.Type)
                return SetState((DualMotorRumbleCommand*)command);

            return -1;
        }
    }
}
#endif