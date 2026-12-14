using System;
using System.Collections.Concurrent;
using System.Threading;
using HIDrogen.Utilities;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace HIDrogen.Backend
{
    internal interface IBackendDevice : IDisposable
    {
        void OnAdded(int backendDeviceId);
        void OnRemoved();

        unsafe long ExecuteCommand(InputDeviceCommand* command);
    }

    internal static class BackendDeviceManager
    {
        private class DeviceEntry
        {
            public IBackendDevice backendDevice;
            public InputDevice inputDevice;

            public int backendDeviceId;
        }

        private struct QueueEntry
        {
            public IBackendDevice backendDevice;
            public InputDeviceDescription description;
            public int backendDeviceId;
        }

        public const int InvalidId = 0;

        // Safety limit, to avoid allocating too much on the stack
        // (InputSystem.StateEventBuffer.kMaxSize)
        private const int kMaxStateSize = 512;

        private static DeviceEntry[] s_BackendDevices = Array.Empty<DeviceEntry>();

        private static readonly ConcurrentDictionary<int, DeviceEntry> s_InputIdLookup = new ConcurrentDictionary<int, DeviceEntry>();

        private static readonly ConcurrentBag<QueueEntry> s_AdditionQueue = new ConcurrentBag<QueueEntry>();
        private static readonly ConcurrentBag<int> s_RemovalQueue = new ConcurrentBag<int>();

        private static readonly CustomInputBuffer s_EventBuffer = new CustomInputBuffer();

        private static int s_BackendDeviceIdAlloc = 0;

        private static int s_MainThreadId;
        private static bool s_Initialized = false;

        private static void CheckInitialized()
        {
            if (!s_Initialized)
            {
                throw new InvalidOperationException("Backend has not been started yet!");
            }
        }

        private static void CheckMainThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != s_MainThreadId)
            {
                throw new InvalidOperationException("This operation must be performed on the main thread.");
            }
        }

        public static void Start()
        {
            if (s_Initialized)
            {
                return;
            }

            s_MainThreadId = Thread.CurrentThread.ManagedThreadId;

            s_Initialized = true;
        }

        public static void Stop()
        {
            if (!s_Initialized)
            {
                return;
            }

            CheckMainThread();

            while (s_AdditionQueue.TryTake(out var pair))
            {
                pair.backendDevice?.Dispose();
            }

            while (s_RemovalQueue.TryTake(out var backendDeviceId))
            {
                // Empty; just clearing the queue here
            }

            s_InputIdLookup.Clear();

            foreach (var entry in s_BackendDevices)
            {
                entry.backendDevice.Dispose();
            }
            s_BackendDevices = Array.Empty<DeviceEntry>();
            s_BackendDeviceIdAlloc = 0;
        }

        public static void Update()
        {
            // Process device removals first, for backends that may remove and re-add a device in the same update
            while (s_RemovalQueue.TryTake(out var backendDeviceId))
            {
                RemoveDeviceNow(backendDeviceId);
            }

            while (s_AdditionQueue.TryTake(out var entry))
            {
                TryAddDeviceNow(entry.backendDevice, entry.description, entry.backendDeviceId);
            }

            FlushEventBuffer();
        }

        private static int AllocateDeviceId()
        {
            int id = Interlocked.Increment(ref s_BackendDeviceIdAlloc);

            if (id >= s_BackendDevices.Length)
            {
                int newSize = NumberUtils.AlignToMultiple(id, 8);
                Array.Resize(ref s_BackendDevices, newSize);
            }

            return id;
        }

        private static bool TryGetEntryByBackendId(int backendDeviceId, out DeviceEntry entry)
        {
            if (backendDeviceId < 0 ||
                backendDeviceId >= s_BackendDevices.Length ||
                backendDeviceId == InvalidId)
            {
                entry = default;
                return false;
            }

            entry = s_BackendDevices[backendDeviceId];
            return true;
        }

        private static bool TryGetEntryByInputDevice(InputDevice inputDevice, out DeviceEntry entry)
        {
            return s_InputIdLookup.TryGetValue(inputDevice.deviceId, out entry);
        }

        public static int QueueDeviceAdd(IBackendDevice backendDevice, InputDeviceDescription description)
        {
            int backendDeviceId = AllocateDeviceId();

            var entry = new QueueEntry()
            {
                backendDevice = backendDevice,
                description = description,
                backendDeviceId = backendDeviceId,
            };
            s_AdditionQueue.Add(entry);

            return backendDeviceId;
        }

        public static void QueueDeviceRemove(int backendDeviceId)
        {
            s_RemovalQueue.Add(backendDeviceId);
        }

        public static bool TryAddDeviceNow(
            IBackendDevice backendDevice,
            InputDeviceDescription description,
            out int backendDeviceId
        )
        {
            backendDeviceId = AllocateDeviceId();
            return TryAddDeviceNow(backendDevice, description, backendDeviceId);
        }

        private static bool TryAddDeviceNow(
            IBackendDevice backendDevice,
            InputDeviceDescription description,
            int backendDeviceId
        )
        {
            CheckInitialized();
            CheckMainThread();

            if (!TryAddInputDevice(description, out var inputDevice))
            {
                backendDevice.Dispose();
                return false;
            }

            var entry = new DeviceEntry()
            {
                backendDevice = backendDevice,
                inputDevice = inputDevice,
                backendDeviceId = backendDeviceId,
            };
            s_BackendDevices[backendDeviceId] = entry;

            s_InputIdLookup.TryAdd(inputDevice.deviceId, entry);

            backendDevice.OnAdded(backendDeviceId);

            return true;
        }

        public static void RemoveDeviceNow(int backendDeviceId)
        {
            CheckInitialized();
            CheckMainThread();

            if (TryGetEntryByBackendId(backendDeviceId, out var entry))
            {
                entry.backendDevice.OnRemoved();

                s_BackendDevices[backendDeviceId] = null;
                s_InputIdLookup.TryRemove(backendDeviceId, out _);

                entry.backendDevice.Dispose();
            }
        }

        private static bool TryAddInputDevice(InputDeviceDescription description, out InputDevice inputDevice)
        {
            // The input system will throw if a device layout can't be found
            try
            {
                inputDevice = InputSystem.AddDevice(description);
                return true;
            }
            catch (Exception ex)
            {
                // Exception filters not used here, as they ended up being more surprising
                // than helpful with how non-matching ArgumentExceptions were allowed to go
                // uncaught, and addressing that with a second ArgumentException block with
                // no filter just resulted in duplication of the log message

                if (ex is ArgumentException argEx && argEx.ParamName == "description")
                {
                    // Silence layout-not-found exception
                    Logging.Verbose(ex);
                }
                else
                {
                    Logging.Exception($"Failed to add device to the input system! (Description '{description}')", ex);
                }

                inputDevice = null;
                return false;
            }
        }

        public static void FlushEventBuffer()
        {
            CheckInitialized();

            using (var buffer = s_EventBuffer.SwapBuffer())
            {
                foreach (var eventPtr in buffer)
                {
                    try
                    {
                        InputSystem.QueueEvent(eventPtr);
                    }
                    catch (Exception ex)
                    {
                        Logging.Exception("Error when flushing an event!", ex);
                    }
                }
            }
        }

        public static void OnDeviceChange(InputDevice inputDevice, InputDeviceChange change)
        {
            if (!s_Initialized)
            {
                return;
            }

            if (!TryGetEntryByInputDevice(inputDevice, out var entry))
            {
                return;
            }

            if (change == InputDeviceChange.Removed)
            {
                RemoveDeviceNow(entry.backendDeviceId);
            }
        }

        public static unsafe long? OnDeviceCommand(InputDevice inputDevice, InputDeviceCommand* command)
        {
            if (!s_Initialized)
            {
                return null;
            }

            if (inputDevice == null || command == null)
            {
                return null;
            }

            if (TryGetEntryByInputDevice(inputDevice, out var entry))
            {
                return entry.backendDevice.ExecuteCommand(command);
            }

            return null;
        }

        public static void QueueEvent(InputEventPtr eventPtr)
        {
            CheckInitialized();
            s_EventBuffer.QueueEvent(eventPtr);
        }

        public static void QueueEvent<TEvent>(ref TEvent inputEvent)
            where TEvent : struct, IInputEventTypeInfo
        {
            CheckInitialized();
            s_EventBuffer.QueueEvent(ref inputEvent);
        }

        public static void QueueResetEvent(int backendDeviceId, bool hardReset = false)
        {
            if (!TryGetEntryByBackendId(backendDeviceId, out var entry))
            {
                return;
            }

            var reset = DeviceResetEvent.Create(entry.inputDevice.deviceId, hardReset);
            QueueEvent(ref reset);
        }

        public static unsafe void QueueStateEvent<TState>(int backendDeviceId, ref TState state)
            where TState : unmanaged, IInputStateTypeInfo
        {
            QueueStateEvent(backendDeviceId, state.format, UnsafeUtility.AddressOf(ref state), sizeof(TState));
        }

        public static unsafe void QueueStateEvent(int backendDeviceId, FourCC format, byte[] stateBuffer)
        {
            fixed (byte* ptr = stateBuffer)
            {
                QueueStateEvent(backendDeviceId, format, ptr, stateBuffer.Length);
            }
        }

        public static unsafe void QueueStateEvent(int backendDeviceId, FourCC format, byte[] buffer, int offset, int count)
        {
            BufferUtils.ValidateBufferArguments(buffer, offset, count);

            fixed (byte* ptr = buffer)
            {
                QueueStateEvent(backendDeviceId, format, ptr + offset, count);
            }
        }

        public static unsafe void QueueStateEvent(int backendDeviceId, FourCC format, NativeArray<byte> stateBuffer)
        {
            QueueStateEvent(backendDeviceId, format, stateBuffer.GetUnsafePtr(), stateBuffer.Length);
        }

        // Based on InputSystem.QueueStateEvent<T>
        public static unsafe void QueueStateEvent(int backendDeviceId, FourCC format, void* stateBuffer, int stateLength)
        {
            if (stateBuffer == null)
            {
                throw new ArgumentNullException(nameof(stateBuffer));
            }

            if (stateLength < 1)
            {
                return;
            }

            if (stateLength > kMaxStateSize)
            {
                Logging.Warning($"State length {stateLength} is rather excessive, no? Ignoring for safety.");
                return;
            }

            if (!TryGetEntryByBackendId(backendDeviceId, out var entry))
            {
                return;
            }

            // Create state buffer
            int eventSize = stateLength + (sizeof(StateEvent) - 1); // StateEvent already includes 1 byte at the end
            byte* _stateEvent = stackalloc byte[eventSize];
            StateEvent* stateEvent = (StateEvent*)_stateEvent;
            *stateEvent = new StateEvent
            {
                baseEvent = new InputEvent(StateEvent.Type, eventSize, entry.inputDevice.deviceId),
                stateFormat = format
            };

            // Copy state data
            UnsafeUtility.MemCpy(stateEvent->state, stateBuffer, stateLength);

            // Queue state event
            QueueEvent((InputEvent*)stateEvent);
        }

        public static unsafe void QueueDeltaStateEvent<TValue>(int backendDeviceId, uint offset, ref TValue value)
            where TValue : unmanaged
        {
            QueueDeltaStateEvent(backendDeviceId, offset, UnsafeUtility.AddressOf(ref value), sizeof(TValue));
        }

        public static unsafe void QueueDeltaStateEvent(int backendDeviceId, uint offset, void* stateBuffer, int stateLength)
        {
            if (stateBuffer == null)
            {
                throw new ArgumentNullException(nameof(stateBuffer));
            }

            if (stateLength < 1)
            {
                return;
            }

            if (stateLength > kMaxStateSize)
            {
                Logging.Warning($"State length {stateLength} is rather excessive, no? Ignoring for safety.");
                return;
            }

            if (!TryGetEntryByBackendId(backendDeviceId, out var entry))
            {
                return;
            }

            // Create state buffer
            int eventSize = stateLength + (sizeof(DeltaStateEvent) - 1); // DeltaStateEvent already includes 1 byte at the end
            byte* _deltaEvent = stackalloc byte[eventSize];
            var deltaEvent = (DeltaStateEvent*)_deltaEvent;

            *deltaEvent = new DeltaStateEvent()
            {
                baseEvent = new InputEvent(DeltaStateEvent.Type, eventSize, entry.inputDevice.deviceId),
                stateFormat = entry.inputDevice.stateBlock.format,
                stateOffset = offset
            };

            // Copy state data
            UnsafeUtility.MemCpy(deltaEvent->deltaState, stateBuffer, stateLength);

            QueueEvent(&deltaEvent->baseEvent);
        }
    }
}
