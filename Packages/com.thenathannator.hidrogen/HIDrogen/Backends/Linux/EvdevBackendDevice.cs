#if UNITY_STANDALONE_LINUX
using System;
using System.Threading;
using HIDrogen.Devices.LowLevel;
using HIDrogen.Imports.Linux;
using HIDrogen.Imports.Posix;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine.InputSystem.LowLevel;

namespace HIDrogen.Backend.Linux
{
    using static Evdev;

    internal class EvdevBackendDevice : IBackendDevice
    {
        private const int kMaxReadRetries = 3;

        private EvdevCapabilities m_Capabilities;

        private fd m_Fd;

        private int m_BackendDeviceId;

        private EvdevStateHandler m_StateHandlerLocked;
        private NativeArray<byte> m_StateLocked;

        private Thread m_ReadThread;
        private EventWaitHandle m_ThreadStop = new EventWaitHandle(false, EventResetMode.ManualReset);

        private bool m_EventDropped;

        public EvdevBackendDevice(fd fd, EvdevCapabilities capabilities)
        {
            m_Fd = fd;
            m_Capabilities = capabilities;

            m_StateHandlerLocked = new EvdevStateHandler(capabilities);

            // State events will be accumulated and sent on SYN_REPORT
            // Using delta-state events is incompatible with PlasticBand-Unity's state translation
            m_StateLocked = new NativeArray<byte>(m_StateHandlerLocked.byteLength, Allocator.Persistent);

            // Clear deadzones
            // No need to lock yet since the read thread hasn't been started yet
            RemoveDeadzonesLocked();
        }

        public void Dispose()
        {
            StopThread();

            m_ThreadStop?.Dispose();
            m_ThreadStop = null;

            if (m_Fd != null)
            {
                // Dear Linux: why is this global data?
                // We need to reset it when we're done, otherwise our changes will continue to apply elsewhere
                RestoreDeadzonesLocked();

                m_Fd?.Dispose();
                m_Fd = null;
            }

            m_StateHandlerLocked = null;

            if (m_StateLocked.IsCreated)
            {
                m_StateLocked.Dispose();
                m_StateLocked = default;
            }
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
            lock (m_Fd)
            {
                SyncStateLocked();
            }

            const int eventBufferCount = 16;
            input_event* eventBuffer = stackalloc input_event[eventBufferCount];
            // Stack-allocated data is not initialized
            UnsafeUtility.MemClear(eventBuffer, eventBufferCount * sizeof(input_event));

            while (!m_ThreadStop.WaitOne(1))
            {
                lock (m_Fd)
                {
                    // Wait for new events to come in
                    if (!IsReadAvailable())
                    {
                        continue;
                    }

                    // Read new events
                    int eventsRead = ReadEvents(eventBuffer, eventBufferCount);
                    if (eventsRead < 0)
                    {
                        continue;
                    }

                    // Keep lock on fd while processing events, to prevent racing with a concurrent SyncState command
                    for (int i = 0; i < eventsRead; i++)
                    {
                        ref readonly var ev = ref eventBuffer[i];
                        ProcessEventLocked(ev);
                    }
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

        private unsafe int ReadEvents(input_event* eventBuffer, int eventBufferCount)
        {
            for (int retryCount = 0; retryCount < kMaxReadRetries; retryCount++)
            {
                int bytesRead = Fcntl.read(m_Fd, eventBuffer, eventBufferCount * sizeof(input_event));
                if (bytesRead >= 0)
                {
                    if (bytesRead % sizeof(input_event) != 0)
                    {
                        Logging.Warning($"Incomplete evdev event read!");
                    }

                    // Successful read
                    return bytesRead / sizeof(input_event);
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

            Logging.LastError($"Failed to read evdev events");
            return -1;
        }

        private void ProcessEventLocked(in input_event ev)
        {
            // Evdev clients are required to ignore events until the next SYN_REPORT when an overrun occurs
            if (m_EventDropped)
            {
                if (ev.type == input_event_type.EV_SYN && ev.code == (int)input_sync_code.SYN_REPORT)
                {
                    m_EventDropped = false;
                    SyncStateLocked();
                }
                return;
            }

            switch (ev.type)
            {
                case input_event_type.EV_SYN:
                {
                    HandleSynLocked((input_sync_code)ev.code);
                    break;
                }
                case input_event_type.EV_KEY:
                {
                    m_StateHandlerLocked.WriteKey(m_StateLocked, (input_key_code)ev.code, ev.value);
                    break;
                }
                case input_event_type.EV_ABS:
                {
                    m_StateHandlerLocked.WriteAbs(m_StateLocked, (input_abs_code)ev.code, ev.value);
                    break;
                }
                case input_event_type.EV_REL:
                {
                    m_StateHandlerLocked.WriteRel(m_StateLocked, (input_rel_code)ev.code, ev.value);
                    break;
                }
            }
        }

        private void HandleSynLocked(input_sync_code code)
        {
            switch (code)
            {
                case input_sync_code.SYN_DROPPED:
                {
                    // Ignore events until next SYN_REPORT
                    m_EventDropped = true;
                    break;
                }
                case input_sync_code.SYN_REPORT:
                {
                    SendStateLocked();
                    break;
                }
            }
        }

        private void SendStateLocked()
        {
            BackendDeviceManager.QueueStateEvent(m_BackendDeviceId, EvdevDefinitions.InputFormat, m_StateLocked);

            // Clear rels, they don't have persistent state
            m_StateHandlerLocked.ClearRel(m_StateLocked);
        }

        private unsafe void SyncStateLocked()
        {
            UnsafeUtility.MemClear(m_StateLocked.GetUnsafePtr(), m_StateLocked.Length);

            // The entire keymask must be grabbed all at once
            var keyMaskPtr = stackalloc UIntPtr[KEY_MAX_LONGS];
            var keyMask = new EvdevBits<input_key_code>(keyMaskPtr, KEY_MAX_LONGS);
            if (keyMask.Populate(m_Fd, EVIOCGKEY(keyMask.count)) < 0)
            {
                Logging.LastError("Failed to sync evdev key mask");
            }
            else for (int i = 0; i < m_Capabilities.supportedKeys.Length; i++)
            {
                var keyCode = m_Capabilities.supportedKeys[i];
                m_StateHandlerLocked.WriteKey(m_StateLocked, keyCode, keyMask.TestBit(keyCode) ? 1 : 0);
            }

            for (int i = 0; i < m_Capabilities.supportedAbs.Length; i++)
            {
                var abs = m_Capabilities.supportedAbs[i];

                var absInfo = new input_absinfo();
                if (Ioctl.ioctl(m_Fd, EVIOCGABS(abs.code), ref absInfo) < 0)
                {
                    if (Posix.errno.IsDeviceDisconnect())
                    {
                        return;
                    }

                    Logging.LastError("Failed to sync evdev abs value");
                    absInfo.value = 0;
                }

                m_StateHandlerLocked.WriteAbs(m_StateLocked, abs.code, absInfo.value);
            }

            // Relative axes should not be synced; attempting to do so will just make them jitter briefly
            // for (int i = 0; i < m_Capabilities.supportedRel.Length; i++)
            // {
            // }

            SendStateLocked();
        }

        private void RemoveDeadzonesLocked()
        {
            for (int i = 0; i < m_Capabilities.supportedAbs.Length; i++)
            {
                var abs = m_Capabilities.supportedAbs[i];

                // Retrieve current state to avoid overwriting value/min/max
                var absInfo = new input_absinfo();
                if (Ioctl.ioctl(m_Fd, EVIOCGABS(abs.code), ref absInfo) < 0)
                {
                    if (Posix.errno.IsDeviceDisconnect())
                    {
                        return;
                    }

                    Logging.LastError("Failed to get evdev absinfo");
                    continue;
                }

                absInfo.fuzz = 0;
                absInfo.flat = 0;

                if (Ioctl.ioctl(m_Fd, EVIOCSABS(abs.code), ref absInfo) < 0)
                {
                    if (Posix.errno.IsDeviceDisconnect())
                    {
                        return;
                    }

                    Logging.LastError("Failed to set evdev absinfo");
                    continue;
                }
            }
        }

        private void RestoreDeadzonesLocked()
        {
            for (int i = 0; i < m_Capabilities.supportedAbs.Length; i++)
            {
                var abs = m_Capabilities.supportedAbs[i];

                // Retrieve current state to avoid overwriting value/min/max
                var newAbsInfo = new input_absinfo();
                if (Ioctl.ioctl(m_Fd, EVIOCGABS(abs.code), ref newAbsInfo) < 0)
                {
                    if (Posix.errno.IsDeviceDisconnect())
                    {
                        return;
                    }

                    Logging.LastError("Failed to get evdev absinfo");
                    continue;
                }

                // Restore from memory
                newAbsInfo.fuzz = abs.info.fuzz;
                newAbsInfo.flat = abs.info.flat;

                if (Ioctl.ioctl(m_Fd, EVIOCSABS(abs.code), ref newAbsInfo) < 0)
                {
                    if (Posix.errno.IsDeviceDisconnect())
                    {
                        return;
                    }

                    Logging.LastError("Failed to set evdev absinfo");
                    continue;
                }
            }
        }

        private unsafe long SyncState(InputDeviceCommand* _command)
        {
            lock (m_Fd)
            {
                SyncStateLocked();
            }

            return InputDeviceCommand.GenericSuccess;
        }

        public unsafe long ExecuteCommand(InputDeviceCommand* command)
        {
            // System commands
            // if (command->type == EnableDeviceCommand.Type)
            //     return Enable(command);
            // if (command->type == DisableDeviceCommand.Type)
            //     return Disable(command);
            // if (command->type == QueryEnabledStateCommand.Type)
            //     return IsEnabled(command);
            if (command->type == RequestSyncCommand.Type)
                return SyncState(command);
            // if (command->type == RequestResetCommand.Type)
            //     return ResetState(command);
            // if (command->type == QueryCanRunInBackground.Type)
            //     return CanRunInBackground(command);

            return -1;
        }
    }
}
#endif
