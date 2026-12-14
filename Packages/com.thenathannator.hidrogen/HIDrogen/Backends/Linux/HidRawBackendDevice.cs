#if UNITY_STANDALONE_LINUX
using System.Text;
using System.Threading;
using HIDrogen.Devices.LowLevel;
using HIDrogen.Imports.Linux;
using HIDrogen.Imports.Posix;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.InputSystem.HID;
using UnityEngine.InputSystem.LowLevel;

namespace HIDrogen.Backend.Linux
{
    using static HidRaw;

    internal class HidRawBackendDevice : IBackendDevice
    {
        private const int kMaxReadRetries = 3;

        private HID.HIDDeviceDescriptor m_Descriptor;

        private fd m_Fd;

        private int m_BackendDeviceId;

        private Thread m_ReadThread;
        private EventWaitHandle m_ThreadStop = new EventWaitHandle(false, EventResetMode.ManualReset);

        public HidRawBackendDevice(fd fd, HID.HIDDeviceDescriptor descriptor)
        {
            m_Fd = fd;
            m_Descriptor = descriptor;
        }

        public void Dispose()
        {
            StopThread();

            m_ThreadStop?.Dispose();
            m_ThreadStop = null;

            m_Fd?.Dispose();
            m_Fd = null;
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

        private unsafe void ReadThread()
        {
            int readBufferSize = m_Descriptor.inputReportSize;
            byte* readBuffer = stackalloc byte[readBufferSize];
            // Stack-allocated data is not initialized
            UnsafeUtility.MemClear(readBuffer, readBufferSize);

            while (!m_ThreadStop.WaitOne(1))
            {
                int bytesRead = 0;
                lock (m_Fd)
                {
                    // Wait for new reports to come in
                    if (!IsReadAvailable())
                    {
                        continue;
                    }

                    // Read new report
                    bytesRead = ReadReport(readBuffer, readBufferSize);
                    if (bytesRead < 0)
                    {
                        continue;
                    }
                }

                if (bytesRead > 0)
                {
                    BackendDeviceManager.QueueStateEvent(m_BackendDeviceId, HidDefinitions.InputFormat, readBuffer, bytesRead);
                }
            }
        }

        private bool IsReadAvailable()
        {
            var poll = new pollfd(m_Fd, Fcntl.POLLIN);
            int result = Fcntl.poll(ref poll, 0);
            if (result < 0 && Posix.errno != Errno.EINTR)
            {
                Logging.LastError($"Error while polling for device monitor events");
            }

            return result > 0;
        }

        private unsafe int ReadReport(byte* readBuffer, int readBufferSize)
        {
            for (int retryCount = 0; retryCount < kMaxReadRetries; retryCount++)
            {
                int bytesRead = Fcntl.read(m_Fd, readBuffer, readBufferSize);
                if (bytesRead >= 0)
                {
                    // Successful read
                    return bytesRead;
                }

                var errno = Posix.errno;
                if (errno.IsDeviceDisconnect())
                {
                    // Device has been disconnected
                    return -1;
                }

                if (errno.IsReadInterrupt())
                {
                    // Read was interrupted, try again
                    continue;
                }

                break;
            }

            Logging.LastError($"Failed to read hidraw report");
            return -1;
        }

        public unsafe long SendOutput(void* buffer, int bufferSize)
        {
            if (buffer == null || bufferSize < 1)
            {
                return InputDeviceCommand.GenericFailure;
            }

            lock (m_Fd)
            {
                int result = Fcntl.write(m_Fd, buffer, bufferSize);
                return result >= 0 ? InputDeviceCommand.GenericSuccess : InputDeviceCommand.GenericFailure;
            }
        }

        public unsafe long GetFeature(void* buffer, int bufferSize)
        {
            if (buffer == null || bufferSize < 1)
            {
                return InputDeviceCommand.GenericFailure;
            }

            lock (m_Fd)
            {
                int result = Ioctl.ioctl(m_Fd, HIDIOCGFEATURE(bufferSize), (byte*)buffer, bufferSize);
                return result >= 0 ? InputDeviceCommand.GenericSuccess : InputDeviceCommand.GenericFailure;
            }
        }

        public unsafe long SetFeature(void* buffer, int bufferSize)
        {
            if (buffer == null || bufferSize < 1)
            {
                return InputDeviceCommand.GenericFailure;
            }

            lock (m_Fd)
            {
                int result = Ioctl.ioctl(m_Fd, HIDIOCSFEATURE(bufferSize), (byte*)buffer, bufferSize);
                return result >= 0 ? InputDeviceCommand.GenericSuccess : InputDeviceCommand.GenericFailure;
            }
        }

        // Not implemented; not necessary for layout building, and handling split top-level
        // collections properly would require manual report descriptor parsing

        // public long GetReportDescriptorSize()
        // {
        //     int size = 0;
        //     lock (m_Fd)
        //     {
        //         if (Ioctl.ioctl(m_Fd, HIDIOCGRDESCSIZE, ref size) < 0)
        //         {
        //             Logging.LastError("Could not get hidraw descriptor size");
        //             return InputDeviceCommand.GenericFailure;
        //         }
        //     }

        //     // Expected return is the size of the descriptor
        //     return size;
        // }

        // public unsafe long GetReportDescriptor(void* buffer, int bufferSize)
        // {
        //     hidraw_report_descriptor descBuffer = default;
        //     lock (m_Fd)
        //     {
        //         if (Ioctl.ioctl(m_Fd, HIDIOCGRDESCSIZE, ref descBuffer.size) < 0 || bufferSize < descBuffer.size)
        //         {
        //             Logging.LastError("Could not get hidraw descriptor size");
        //             return InputDeviceCommand.GenericFailure;
        //         }

        //         // paranoia clamp
        //         descBuffer.size = Math.Min(descBuffer.size, hidraw_report_descriptor.MAX_DESCRIPTOR_SIZE);

        //         if (Ioctl.ioctl(m_Fd, HIDIOCGRDESC, ref descBuffer) < 0)
        //         {
        //             Logging.LastError("Could not get hidraw descriptor");
        //             return InputDeviceCommand.GenericFailure;
        //         }
        //     }

        //     UnsafeUtility.MemCpy(buffer, descBuffer.value, descBuffer.size);

        //     // Expected return is the size of the descriptor
        //     return descBuffer.size;
        // }

        public unsafe long GetParsedReportDescriptor(void* buffer, int bufferSize)
        {
            if (buffer == null || bufferSize < 1)
            {
                return InputDeviceCommand.GenericFailure;
            }

            // Get string descriptor as a UTF-8 encoded buffer
            string descriptor = JsonUtility.ToJson(m_Descriptor);
            var bytes = Encoding.UTF8.GetBytes(descriptor);
            if (bufferSize < bytes.Length)
            {
                return InputDeviceCommand.GenericFailure;
            }

            fixed (byte* ptr = bytes)
            {
                UnsafeUtility.MemCpy(buffer, ptr, bytes.Length);
            }

            // Expected return is the size of the string buffer
            return bytes.Length;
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
            if (command->type == HidDefinitions.OutputFormat)
                return SendOutput(command->payloadPtr, command->payloadSizeInBytes);
            // These don't have any (documented, at least) format codes
            // if (command->type == HidDefinitions.GetFeatureFormat)
            //     return GetFeature(command->payloadPtr, command->payloadSizeInBytes);
            // if (command->type == HidDefinitions.SetFeatureFormat)
            //     return SetFeature(command->payloadPtr, command->payloadSizeInBytes);

            // Descriptors
            // if (command->type == HID.QueryHIDReportDescriptorSizeDeviceCommandType)
            //     return device.GetReportDescriptorSize();
            // if (command->type == HID.QueryHIDReportDescriptorDeviceCommandType)
            //     return device.GetReportDescriptor(command->payloadPtr, command->payloadSizeInBytes);
            if (command->type == HID.QueryHIDParsedReportDescriptorDeviceCommandType)
                return GetParsedReportDescriptor(command->payloadPtr, command->payloadSizeInBytes);

            return -1;
        }
    }
}
#endif
