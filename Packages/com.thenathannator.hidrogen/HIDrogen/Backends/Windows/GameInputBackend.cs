#if UNITY_STANDALONE_WIN
using System;
using System.Collections.Concurrent;
using SharpGameInput.v0;
using UnityEngine;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.Utilities;

namespace HIDrogen.Backend.Windows
{
    internal partial class GameInputBackend : ICustomInputService
    {
        public const string InterfaceName = "GameInput";
        public static readonly FourCC InputFormat = new FourCC('G', 'I', 'P');
        public static readonly FourCC OutputFormat = new FourCC('G', 'I', 'P', 'O');

        private IGameInput m_GameInput;

        private readonly ConcurrentDictionary<IGameInputDevice, int> m_DeviceIdsByInstance
            = new ConcurrentDictionary<IGameInputDevice, int>();

        private GameInputCallbackToken m_DeviceCallbackToken;

        public GameInputBackend()
        {
            if (!GameInput.Create(out m_GameInput, out int result))
            {
                throw new Exception($"Failed to create GameInput instance: 0x{result:X8}");
            }
        }

        public void Dispose()
        {
            m_GameInput?.Dispose();
            m_GameInput = null;
        }

        public void Start()
        {
            if (!m_GameInput.RegisterDeviceCallback(
                null,
                GameInputKind.RawDeviceReport,
                GameInputDeviceStatus.Connected,
                GameInputEnumerationKind.AsyncEnumeration,
                null,
                OnGameInputDeviceStatusChange,
                out m_DeviceCallbackToken,
                out int result
            ))
            {
                throw new Exception($"Failed to register GameInput device callback: 0x{result:X8}");
            }
        }

        public void LateStart()
        {
        }

        public void Stop()
        {
            m_DeviceCallbackToken?.Dispose();
            m_DeviceCallbackToken = null;

            m_DeviceIdsByInstance.Clear();
        }

        public void Update()
        {
        }

        private void OnGameInputDeviceStatusChange(
            LightGameInputCallbackToken callbackToken,
            object context,
            LightIGameInputDevice device,
            ulong timestamp,
            GameInputDeviceStatus currentStatus,
            GameInputDeviceStatus previousStatus
        )
        {
            // Ignore if connection status hasn't changed
            if ((currentStatus & GameInputDeviceStatus.Connected) == (previousStatus & GameInputDeviceStatus.Connected))
            {
                return;
            }

            ref readonly var info = ref device.GetDeviceInfo();

            // We only cover Xbox One devices
            if (info.deviceFamily != GameInputDeviceFamily.XboxOne && info.deviceFamily != GameInputDeviceFamily.Virtual)
            {
                return;
            }

            // We only support devices with raw reports
            if ((info.supportedInput & GameInputKind.RawDeviceReport) == 0)
            {
                return;
            }

            if ((currentStatus & GameInputDeviceStatus.Connected) != 0)
            {
                var permaDevice = device.ToComPtr().Duplicate();
                var backendDevice = new GameInputBackendDevice(m_GameInput.Duplicate(), permaDevice);
                var description = MakeDescription(permaDevice, info);

                int backendDeviceId = BackendDeviceManager.QueueDeviceAdd(backendDevice, description);
                m_DeviceIdsByInstance.TryAdd(permaDevice, backendDeviceId);
            }
            else if (m_DeviceIdsByInstance.TryRemove(device.ToComPtr(), out int backendDeviceId))
            {
                BackendDeviceManager.QueueDeviceRemove(backendDeviceId);
            }
        }

        private unsafe InputDeviceDescription MakeDescription(IGameInputDevice device, in GameInputDeviceInfo info)
        {
            var capabilities = new GameInputDeviceCapabilities()
            {
                vendorId = info.vendorId,
                productId = info.productId,
            };

            var description = new InputDeviceDescription()
            {
                interfaceName = InterfaceName,
                serial = info.deviceId.ToString(),
                version = info.revisionNumber.ToString(),
                capabilities = JsonUtility.ToJson(capabilities)
            };

            if (info.displayName != null)
            {
                description.product = info.displayName->ToString();
            }

            return description;
        }
    }
}
#endif
