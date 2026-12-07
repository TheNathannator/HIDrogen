#if UNITY_STANDALONE_LINUX
using System;
using System.IO;
using HIDrogen.Devices;
using HIDrogen.Devices.LowLevel;
using HIDrogen.Imports.Linux;
using HIDrogen.Services.Linux;
using HIDrogen.Utilities;
using UnityEngine.InputSystem.LowLevel;

namespace HIDrogen.Backend.Linux
{
    internal struct SteamDeviceInfo : IEquatable<SteamDeviceInfo>
    {
        public string name;
        public ushort vendorId;
        public ushort productId;
        public ulong handle;
        public SteamDeviceType type;

        public static bool operator ==(in SteamDeviceInfo left, in SteamDeviceInfo right)
        {
            return left.name == right.name &&
                left.vendorId == right.vendorId &&
                left.productId == right.productId &&
                left.handle == right.handle &&
                left.type == right.type;
        }

        public static bool operator !=(in SteamDeviceInfo left, in SteamDeviceInfo right)
        {
            return !(left == right);
        }

        public bool Equals(SteamDeviceInfo obj)
        {
            return this == obj;
        }

        public override bool Equals(object obj)
        {
            return obj is SteamDeviceInfo other && Equals(other);
        }

        public override int GetHashCode()
        {
            return handle.GetHashCode();
        }
    }

    internal class LinuxSteamManager : ICustomInputService,
        IUdevProbe
    {
        private const double kFileCheckInterval = 1.0;

        private udev_device[] m_Devices = Array.Empty<udev_device>();
        private SteamDeviceInfo[] m_DeviceInfo = Array.Empty<SteamDeviceInfo>();
        private SteamDeviceInfo[] m_PreviousDeviceInfo = Array.Empty<SteamDeviceInfo>();

        private string m_InfoPath;

        private double m_LastFileCheckTime = double.MinValue;
        private DateTime m_LastFileModifiedTime = DateTime.MinValue;

        public void Dispose()
        {
        }

        void ICustomInputService.Start()
        {
            // SDL has an environment variable to manually enable/disable Steam's virtual gamepads,
            // which defaults to false
            string allowedHint = Environment.GetEnvironmentVariable("SDL_GAMECONTROLLER_ALLOW_STEAM_VIRTUAL_GAMEPAD");
            if (string.IsNullOrEmpty(allowedHint) ||
                allowedHint == "0" ||
                string.Equals(allowedHint, "false", StringComparison.OrdinalIgnoreCase))
            {
                Logging.Verbose($"Disabling support for Steam virtual gamepads due to SDL_GAMECONTROLLER_ALLOW_STEAM_VIRTUAL_GAMEPAD == 0");
                return;
            }

            // Steam stores info about the controller that backs each virtual gamepad in a file,
            // and passes the path to that file to games via an environment variable
            m_InfoPath = Environment.GetEnvironmentVariable("SteamVirtualGamepadInfo");
            if (string.IsNullOrEmpty(m_InfoPath))
            {
                return;
            }

            // TODO: SDL also bails here if running under Wine

            m_LastFileCheckTime = InputState.currentTime;
            m_LastFileModifiedTime = File.GetLastWriteTimeUtc(m_InfoPath);
            RefreshDeviceInfo();
        }

        void ICustomInputService.LateStart()
        {
        }

        void ICustomInputService.Stop()
        {
            for (int i = 0; i < m_Devices.Length; i++)
            {
                m_Devices[i]?.Dispose();
                m_Devices[i] = null;
            }
            m_Devices = Array.Empty<udev_device>();

            for (int i = 0; i < m_DeviceInfo.Length; i++)
            {
                m_DeviceInfo[i] = default;
            }

            for (int i = 0; i < m_PreviousDeviceInfo.Length; i++)
            {
                m_PreviousDeviceInfo[i] = default;
            }

            m_DeviceInfo = Array.Empty<SteamDeviceInfo>();
        }

        void ICustomInputService.Update()
        {
            if (string.IsNullOrEmpty(m_InfoPath))
            {
                return;
            }

            // Periodically check for info updates
            double currentTime = InputState.currentTime;
            if (currentTime >= (m_LastFileCheckTime + kFileCheckInterval))
            {
                m_LastFileCheckTime = currentTime;

                var modifiedTime = File.GetLastWriteTimeUtc(m_InfoPath);
                if (modifiedTime != m_LastFileModifiedTime)
                {
                    m_LastFileModifiedTime = modifiedTime;
                    RefreshDeviceInfo();
                    RefreshDevices();
                }
            }
        }

        public bool ProbeDeviceAdd(udev_context udev, udev_device device)
        {
            if (device.get_subsystem().ToString() != Udev.SubsystemInput)
            {
                return false;
            }

            // We only want the evdev node here, since that's what will be passed to the evdev backend later
            string sysname = device.get_sysname().ToString();
            if (sysname == null || !sysname.StartsWith("event"))
            {
                return false;
            }

            // The parent device is where all the relevant info we need resides
            using (var parent = device.get_parent())
            {
                string vendorIdStr = parent.get_sysattr_value("id/vendor").ToString();
                string productIdStr = parent.get_sysattr_value("id/product").ToString();

                ushort vendorId = NumberUtils.ParseHexU16(vendorIdStr);
                ushort productId = NumberUtils.ParseHexU16(productIdStr);
                if (!IsVirtualController(vendorId, productId))
                {
                    return false;
                }

                // From this point on, no more false returns should occur, as these
                // virtual controllers should *never* be managed by any other backend
                AddVirtualController(udev, parent, device);
            }

            return true;
        }

        private void AddVirtualController(udev_context udev, udev_device parent, udev_device device)
        {
            string name = parent.get_sysattr_value("name").ToString();
            if (string.IsNullOrEmpty(name))
            {
                Logging.Warning($"No name available for Steam virtual controller {device.get_devpath().ToString()}");
                return;
            }

            if (!ParseSlotNumber(name, out int slot))
            {
                Logging.Warning($"Could not parse slot number for Steam virtual controller {name}");
                return;
            }

            if (slot >= m_Devices.Length)
            {
                Array.Resize(ref m_Devices, slot + 1);
            }

            // Make an owned copy of the device, as the one given to us will not
            m_Devices[slot] = device.add_ref();
            AddToEvdev(udev, m_Devices[slot]);
        }

        public void ProbeDeviceRemove(udev_context udev, udev_device device)
        {
            for (int i = 0; i < m_Devices.Length; i++)
            {
                if (m_Devices[i] == device)
                {
                    RemoveFromEvdev(udev, m_Devices[i]);
                    m_Devices[i]?.Dispose();
                    m_Devices[i] = null;
                }
            }
        }

        private void RefreshDevices()
        {
            Logging.Verbose("Refreshing Steam virtual devices");

            var udev = BackendManager.TryGetService<UdevDeviceMonitor>()?.udev;
            if (udev == null)
            {
                return;
            }

            for (int i = 0; i < m_Devices.Length; i++)
            {
                var device = m_Devices[i];
                if (device == null)
                {
                    continue;
                }

                if (m_DeviceInfo[i] != m_PreviousDeviceInfo[i])
                {
                    RemoveFromEvdev(udev, m_Devices[i]);
                    AddToEvdev(udev, m_Devices[i]);
                }
            }
        }

        private void AddToEvdev(udev_context udev, udev_device device)
        {
            var filter = BackendManager.TryGetService<LinuxDeviceFilter>();
            if (filter != null && GetVirtualDeviceInfo(device, out var steamInfo))
            {
                var deviceInfo = new LinuxDeviceInfo()
                {
                    // Name is deliberately omitted, in case the provided name ends up matching a banned pattern
                    // (we already know this is a gamepad, so it should never be invalid due to bans for other kinds of devices)
                    // product = steamInfo.name,
                    vendorId = steamInfo.vendorId,
                    productId = steamInfo.productId,
                    steamDeviceType = steamInfo.type,
                };
                if (filter.IsDeviceAllowed(deviceInfo))
                {
                    // This device needs to be handled by the input system
                    Logging.Verbose($"Ignoring Steam virtual gamepad for device that needs to be handled by us");
                    return;
                }
            }

            var evdev = BackendManager.TryGetBackend<EvdevBackend>();
            if (evdev != null)
            {
                evdev.ProbeDeviceAdd(udev, device);
            }
        }

        private void RemoveFromEvdev(udev_context udev, udev_device device)
        {
            var evdev = BackendManager.TryGetBackend<EvdevBackend>();
            if (evdev != null)
            {
                evdev.ProbeDeviceRemove(udev, device);
            }
        }

        public static bool IsVirtualController(ushort vendorId, ushort productId)
        {
            return vendorId == SteamVirtualController.VendorId &&
                productId == SteamVirtualController.ProductId;
        }

        private static bool ParseSlotNumber(string name, out int slot)
        {
            slot = -1;

            // "Microsoft X-Box 360 pad 0"
            // SDL only looks for "pad " when getting the index
            const string slotNumPrefix = "pad ";
            int index = name.IndexOf(slotNumPrefix);
            if (index < 0)
            {
                return false;
            }

            index += slotNumPrefix.Length;
            return NumberUtils.TryParseIntegerI32(name.Substring(index), out slot);
        }

        public bool GetVirtualDeviceInfo(
            udev_device device,
            out SteamDeviceInfo info
        )
        {
            for (int i = 0; i < m_Devices.Length; i++)
            {
                if (m_Devices[i] == device)
                {
                    if (i >= m_DeviceInfo.Length || m_DeviceInfo[i] == default)
                    {
                        Logging.Warning(
                            $"Info for virtual gamepad slot {i + 1} has not been retrieved yet! " +
                            "Device probing should have been deferred until this was retrieved..."
                        );
                        info = default;
                        return false;
                    }

                    info = m_DeviceInfo[i];
                    return true;
                }
            }

            info = default;
            return false;
        }

        private void RefreshDeviceInfo()
        {
            Logging.Verbose("Refreshing Steam device info");

            if (m_PreviousDeviceInfo.Length < m_DeviceInfo.Length)
            {
                Array.Resize(ref m_PreviousDeviceInfo, m_DeviceInfo.Length);
            }

            for (int i = 0; i < m_DeviceInfo.Length; i++)
            {
                m_PreviousDeviceInfo[i] = m_DeviceInfo[i];
                m_DeviceInfo[i] = default;
            }

            using (var file = File.OpenText(m_InfoPath))
            {
                // Example file:
                // [slot 0]
                // name=Steam Controller
                // VID=0x28de
                // PID=0x1302
                // handle=0x0004fa9961904bba
                // type=steam

                int slot = -1;
                var info = new SteamDeviceInfo();

                void FinishInfo()
                {
                    if (slot >= 0)
                    {
                        if (slot >= m_DeviceInfo.Length)
                        {
                            Array.Resize(ref m_DeviceInfo, slot + 1);
                        }

                        m_DeviceInfo[slot] = info;
                    }

                    slot = -1;
                    info = new SteamDeviceInfo();
                }

                string line;
                while ((line = file.ReadLine()) != null)
                {
                    const string slotStart = "[slot ";
                    const string slotEnd = "]";

                    int startIndex = line.IndexOf(slotStart);
                    if (startIndex >= 0)
                    {
                        FinishInfo();

                        int endIndex = line.IndexOf(slotEnd);
                        if (endIndex < 0 || endIndex < startIndex)
                        {
                            continue;
                        }
                        startIndex += slotStart.Length;

                        string numText = line.Substring(startIndex, endIndex - startIndex);
                        if (!NumberUtils.TryParseHexI32(numText, out int newSlot))
                        {
                            continue;
                        }

                        slot = newSlot;
                    }

                    if (slot < 0)
                    {
                        continue;
                    }

                    int delimiterIndex = line.IndexOf('=');
                    if (delimiterIndex < 0)
                    {
                        continue;
                    }

                    string key = line.Substring(0, delimiterIndex).Trim();
                    string value = line.Substring(delimiterIndex + 1).Trim();
                    switch (key)
                    {
                        case "name":
                        {
                            // Skip device names that are unlocalized, e.g. "#controller_xbox360"
                            if (!value.StartsWith("#"))
                            {
                                info.name = value;
                            }
                            break;
                        }
                        case "VID":
                        {
                            info.vendorId = (ushort)NumberUtils.ParseHexU32(value);
                            break;
                        }
                        case "PID":
                        {
                            info.productId = (ushort)NumberUtils.ParseHexU32(value);
                            break;
                        }
                        case "type":
                        {
                            switch (value)
                            {
                                case "unknown": info.type = SteamDeviceType.Unknown; break;
                                case "standard": info.type = SteamDeviceType.Standard; break;
                                case "xbox360": info.type = SteamDeviceType.Xbox360; break;
                                case "xboxone": info.type = SteamDeviceType.XboxOne; break;
                                case "ps3": info.type = SteamDeviceType.PS3; break;
                                case "ps4": info.type = SteamDeviceType.PS4; break;
                                case "ps5": info.type = SteamDeviceType.PS5; break;
                                case "switchpro": info.type = SteamDeviceType.SwitchPro; break;
                                case "joyconleft": info.type = SteamDeviceType.JoyconLeft; break;
                                case "joyconright": info.type = SteamDeviceType.JoyconRight; break;
                                case "joyconpair": info.type = SteamDeviceType.JoyconPair; break;
                                case "gamecube": info.type = SteamDeviceType.Gamecube; break;
                                case "steam": info.type = SteamDeviceType.Steam; break;
                            }
                            break;
                        }
                    }
                }

                FinishInfo();
            }
        }
    }
}
#endif