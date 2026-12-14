#if UNITY_STANDALONE_WIN
using System;
using System.Threading;
using HIDrogen.Devices.LowLevel;
using HIDrogen.Imports.Windows;
using SharpGameInput.v0;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine.InputSystem.LowLevel;

namespace HIDrogen.Backend.Windows
{
    [Serializable]
    internal struct GameInputDeviceCapabilities
    {
        public int vendorId;
        public int productId;
    }

    internal class GameInputBackendDevice : IBackendDevice
    {
        private IGameInput m_GameInput;
        private IGameInputDevice m_GipDevice;

        private int m_BackendDeviceId;

        private GameInputCallbackToken m_ReadingCallbackToken;

        private Thread m_ReadThread;
        private EventWaitHandle m_ThreadStop = new EventWaitHandle(false, EventResetMode.ManualReset);

        private NativeArray<byte> m_LastReport = new NativeArray<byte>(1, Allocator.Persistent);
        private int m_LastReportLength = 0;

        public GameInputBackendDevice(IGameInput gameInput, IGameInputDevice gipDevice)
        {
            m_GameInput = gameInput;
            m_GipDevice = gipDevice;
        }

        // No finalizer, all resources are managed

        public void Dispose()
        {
            StopThread();

            m_ThreadStop?.Dispose();
            m_ThreadStop = null;

            m_LastReport.Dispose();

            m_GameInput?.Dispose();
            m_GameInput = null;

            m_GipDevice?.Dispose();
            m_GipDevice = null;
        }

        public void OnAdded(int backendDeviceId)
        {
            m_BackendDeviceId = backendDeviceId;

            if (!m_GameInput.RegisterReadingCallback(
                m_GipDevice,
                GameInputKind.RawDeviceReport,
                0,
                null,
                ReadCallback,
                out m_ReadingCallbackToken,
                out int result
            ))
            {
                // RegisterReadingCallback is not implemented at the time of writing,
                // so we fall back to polling on failure
                if (result != (int)HResult.E_NOTIMPL)
                {
                    Logging.Verbose($"Couldn't register GameInput reading callback, falling back to manual polling. Error result: 0x{result:X4}");
                }

                StartThread();
            }
        }

        public void OnRemoved()
        {
            m_ReadingCallbackToken?.Dispose();
            m_ReadingCallbackToken = null;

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

        private void ReadCallback(
            LightGameInputCallbackToken token,
            object context,
            LightIGameInputReading reading,
            bool hasOverrunOccurred
        )
        {
            // Unfolded `using (reading)` statement due to C# 7.3 limitations
            try
            {
                HandleReading(reading);
            }
            finally
            {
                reading.Dispose();
            }
        }

        private void ReadThread()
        {
            // We unfortunately can't rely on timestamp to determine state change,
            // as guitar axis changes do not change the timestamp
            // ulong lastTimestamp = 0;
            while (!m_ThreadStop.WaitOne(1))
            {
                int hResult = m_GameInput.GetCurrentReading(GameInputKind.RawDeviceReport, m_GipDevice, out var reading);
                if (hResult < 0)
                {
                    if (hResult == (int)GameInputResult.ReadingNotFound)
                    {
                        continue;
                    }

                    if (hResult != (int)GameInputResult.DeviceDisconnected)
                    {
                        Logging.Error($"Failed to get current reading: 0x{hResult:X8}");
                    }
                    break;
                }

                // Unfolded `using (reading)` statement due to C# 7.3 limitations
                try
                {
                    // // Ignore unchanged reports
                    // ulong timestamp = reading.GetTimestamp();
                    // if (lastTimestamp == timestamp)
                    //     continue;
                    // lastTimestamp = timestamp;

                    HandleReading(reading);
                }
                finally
                {
                    reading.Dispose();
                }
            }
        }

        private unsafe void HandleReading(LightIGameInputReading reading)
        {
            if (!reading.GetRawReport(out var rawReport))
            {
                return;
            }

            // Unfolded `using (rawReport)` statement due to C# 7.3 limitations
            try
            {
                const int minReportSize = 10;
                const int maxReportSize = 64 + 1; // + 1 to accomodate report ID

                byte reportId = (byte)rawReport.GetReportInfo().id;

                // Newer versions of GameInput don't support background raw reports for GIP devices, and will
                // send empty reports when the window loses focus. Interpret this as a device reset event to
                // avoid an exception when using `eventPtr.EnumerateControls()` on state events for
                // PlasticBand-Unity's translating devices, caused by the empty report being less than the
                // expected size which makes state translation reject the state.
                if (rawReport.GetRawDataSize() == UIntPtr.Zero)
                {
                    BackendDeviceManager.QueueResetEvent(m_BackendDeviceId);
                    return;
                }

                byte* buffer = stackalloc byte[maxReportSize];
                buffer[0] = (byte)rawReport.GetReportInfo().id;

                int readSize = (int)rawReport.GetRawData((UIntPtr)maxReportSize - 1, buffer + 1);
                readSize += 1; // + 1 to accomodate report ID

                // hack: ensure a minimum report size, for PlasticBand state translation purposes
                // excess bytes will be invisible to any device layouts not expecting them
                if (readSize < minReportSize)
                {
                    // stack-allocated buffers are not initialized, make sure the excess bytes are zeroed out
                    UnsafeUtility.MemSet(buffer + readSize, 0, minReportSize - readSize);
                    readSize = minReportSize;
                }

                if (readSize == m_LastReportLength &&
                    UnsafeUtility.MemCmp(buffer, m_LastReport.GetUnsafeReadOnlyPtr(), readSize) == 0)
                {
                    return;
                }

                if (m_LastReport.Length < readSize)
                {
                    m_LastReport.Dispose();
                    m_LastReport = new NativeArray<byte>(readSize, Allocator.Persistent);
                }

                UnsafeUtility.MemCpy(m_LastReport.GetUnsafePtr(), buffer, readSize);
                m_LastReportLength = readSize;

                BackendDeviceManager.QueueStateEvent(m_BackendDeviceId, GameInputDefinitions.InputFormat, buffer, readSize);
            }
            finally
            {
                rawReport.Dispose();
            }
        }

        public unsafe long SendReport(void* _buffer, int bufferLength)
        {
            if (_buffer == null || bufferLength < 1)
            {
                return InputDeviceCommand.GenericFailure;
            }

            byte* buffer = (byte*)_buffer;
            byte reportId = *buffer++;
            bufferLength--;

            int hResult = m_GipDevice.CreateRawDeviceReport(reportId, GameInputRawDeviceReportKind.Output, out var report);
            if (hResult < 0)
            {
                if (hResult == (int)GameInputResult.DeviceDisconnected)
                {
                    return InputDeviceCommand.GenericFailure;
                }

                Logging.Error($"Failed to create raw report: 0x{hResult:X8}");
                return InputDeviceCommand.GenericFailure;
            }

            // Unfolded `using (report)` statement due to C# 7.3 limitations
            try
            {
                if (!report.SetRawData((UIntPtr)bufferLength, buffer))
                {
                    Logging.Error("Failed to set raw report data!");
                    return InputDeviceCommand.GenericFailure;
                }

                hResult = m_GipDevice.SendRawDeviceOutput(report);
                if (hResult < 0)
                {
                    // This call is not implemented as of the time of writing,
                    // ignore and treat as success
                    if (hResult == (int)HResult.E_NOTIMPL)
                    {
                        return InputDeviceCommand.GenericSuccess;
                    }

                    if (hResult == (int)GameInputResult.DeviceDisconnected)
                    {
                        return InputDeviceCommand.GenericFailure;
                    }

                    Logging.Error($"Failed to send raw report: 0x{hResult:X8}");
                    return InputDeviceCommand.GenericFailure;
                }

                return InputDeviceCommand.GenericSuccess;
            }
            finally
            {
                report.Dispose();
            }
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
            if (command->type == GameInputDefinitions.OutputFormat)
                return SendReport(command->payloadPtr, command->payloadSizeInBytes);

            return -1;
        }
    }
}
#endif