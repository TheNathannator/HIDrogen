#if UNITY_STANDALONE_LINUX
using System;
using System.Collections.Generic;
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
        private class DeviceInstance
        {
            public udev_device device;
            public int slot;
            public SteamDeviceInfo activeInfo;
            public bool addedToEvdev;
        }

        private const int kDefaultControllerCount = 4;
        private const double kFileCheckInterval = 1.0;
        private const double kDeferInfoDuration = 1.0;

        private readonly Dictionary<string, DeviceInstance> m_DevicesBySyspath
            = new Dictionary<string, DeviceInstance>();

        private SteamDeviceInfo[] m_DeviceInfo = new SteamDeviceInfo[kDefaultControllerCount];

        private string m_InfoPath;

        private double m_LastFileCheckTime = double.MinValue;
        private DateTime m_LastFileModifiedTime = DateTime.MinValue;

        private double m_DeferInfoChangeEnd = double.MinValue;
        private bool m_DeferringInfoChange = false;

        private UdevDeviceMonitor m_DeviceMonitor;

        public void Dispose()
        {
        }

        void ICustomInputService.Start()
        {
            m_DeviceMonitor = BackendManager.TryGetService<UdevDeviceMonitor>();
            if (m_DeviceMonitor == null)
            {
                Logging.Error($"udev device monitor is required for Steam manager!");
                return;
            }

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
            foreach (var instance in m_DevicesBySyspath.Values)
            {
                instance.device?.Dispose();
            }
            m_DevicesBySyspath.Clear();

            m_DeviceInfo = Array.Empty<SteamDeviceInfo>();
        }

        void ICustomInputService.Update()
        {
            if (m_DeviceMonitor == null || string.IsNullOrEmpty(m_InfoPath))
            {
                return;
            }

            // Periodically check for info updates
            double currentTime = InputState.currentTime;
            if (currentTime >= (m_LastFileCheckTime + kFileCheckInterval))
            {
                m_LastFileCheckTime = currentTime;

                var modifiedTime = File.GetLastWriteTime(m_InfoPath);
                if (modifiedTime != m_LastFileModifiedTime)
                {
                    // Wait a bit after info changes before processing updates,
                    // to debounce repeated changes and mitigate TOCTOU issues
                    // if (!m_DeferringInfoChange)
                    // {
                    //     m_DeferringInfoChange = true;
                    //     m_DeferInfoChangeEnd = currentTime + kDeferInfoDuration;
                    // }
                    // else if (currentTime >= m_DeferInfoChangeEnd)
                    // {
                    //     m_DeferringInfoChange = false;
                        m_LastFileModifiedTime = modifiedTime;
                        RefreshDeviceInfo();
                    // }
                }
            }

            foreach (var instance in m_DevicesBySyspath.Values)
            {
                EnsureLength(ref m_DeviceInfo, instance.slot + 1);

                var currentInfo = m_DeviceInfo[instance.slot];

                // Device info can change
                if (instance.addedToEvdev && instance.activeInfo != currentInfo)
                {
                    DisconnectFromEvdev(m_DeviceMonitor.udev, instance.device, instance.slot);
                    instance.activeInfo = default;
                    instance.addedToEvdev = false;
                }

                if (!instance.addedToEvdev && currentInfo != default)
                {
                    ConnectToEvdev(m_DeviceMonitor.udev, instance.device, instance.slot);
                    instance.activeInfo = m_DeviceInfo[instance.slot];
                    instance.addedToEvdev = true;
                }
            }
        }

        public bool ProbeDeviceAdd(udev_context udev, udev_device device)
        {
            if (!IsVirtualController(device))
            {
                return false;
            }

            // From this point on, the device should always be claimed;
            // these virtual controllers should *never* be managed by any other backend
            ProcessDeviceAdd(udev, device);
            return true;
        }

        public void ProbeDeviceRemove(udev_context udev, udev_device device)
        {
            if (!IsVirtualController(device) ||
                !GetSlotNumber(device, out int slot))
            {
                return;
            }

            string syspath = device.get_syspath().ToString();
            if (syspath != null && m_DevicesBySyspath.TryGetValue(syspath, out var instance))
            {
                m_DevicesBySyspath.Remove(syspath);

                DisconnectFromEvdev(udev, instance.device, slot);
                instance.device.Dispose();
            }
        }

        private void ProcessDeviceAdd(udev_context udev, udev_device device)
        {
            string syspath = device.get_syspath().ToString();
            if (syspath == null)
            {
                Logging.Warning($"No syspath for Steam virtual controller {device.get_devnode().ToString()}");
                return;
            }

            if (m_DevicesBySyspath.ContainsKey(syspath))
            {
                Logging.Warning($"Duplicate Steam device encountered: devnode {device.get_devnode().ToString()}, syspath {syspath}");
                return;
            }

            if (!GetSlotNumber(device, out int slot))
            {
                Logging.Warning($"Could not parse slot number for Steam virtual controller {device.get_devnode().ToString()}");
                return;
            }

            EnsureLength(ref m_DeviceInfo, slot + 1);

            Logging.Verbose($"Adding Steam evdev device {device.get_devnode().ToString()}");
            m_DevicesBySyspath.Add(syspath, new DeviceInstance()
            {
                // Make an owned copy of the device, as the one given to us will not persist past probing
                device = device.add_ref(),
                slot = slot,
            });
        }

        private void ConnectToEvdev(udev_context udev, udev_device device, int slot)
        {
            if (GetVirtualDeviceInfo(device, out var steamInfo))
            {
                var filter = BackendManager.TryGetService<LinuxDeviceFilter>();
                if (filter != null &&
                    // Name is deliberately omitted, in case the provided name ends up matching a banned pattern
                    // (we already know this is a gamepad, so it should never be invalid due to bans for other kinds of devices)
                    filter.IsDeviceAllowed(device, input_bus_type.USB, null, steamInfo.vendorId, steamInfo.productId, false))
                {
                    // This device needs to be handled by the input system
                    Logging.Verbose(
                        $"Ignoring Steam evdev device for device that needs to be handled by us " +
                        $"(real device: {steamInfo.vendorId:X4}:{steamInfo.productId:X4}, {steamInfo.name})"
                    );
                    return;
                }

                Logging.Verbose(
                    $"Connecting Steam evdev device {device.get_devnode().ToString()} " +
                    $"(real device: {steamInfo.vendorId:X4}:{steamInfo.productId:X4}, {steamInfo.name})"
                );
            }

            if (!BackendManager.TryGetBackend<EvdevBackend>().TryProbeAdd(udev, device))
            {
                Logging.Verbose($"Failed to add Steam evdev device {device.get_devnode().ToString()}");
            }
        }

        private void DisconnectFromEvdev(udev_context udev, udev_device device, int slot)
        {
            if (GetVirtualDeviceInfo(device, out var steamInfo))
            {
                Logging.Verbose(
                    $"Disconnecting Steam evdev device {device.get_devnode().ToString()} " +
                    $"(real device: {steamInfo.vendorId:X4}:{steamInfo.productId:X4}, {steamInfo.name})"
                );
            }

            BackendManager.TryGetBackend<EvdevBackend>().TryProbeRemove(udev, device);
        }

        public static bool IsVirtualController(ushort vendorId, ushort productId)
        {
            return vendorId == EvdevSteamVirtualController.VendorId &&
                productId == EvdevSteamVirtualController.ProductId;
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

        private static bool IsVirtualController(udev_device device)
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
                return IsVirtualController(vendorId, productId);
            }
        }

        private static bool GetSlotNumber(udev_device device, out int slot)
        {
            slot = -1;

            using (var parent = device.get_parent())
            {
                string name = parent.get_sysattr_value("name").ToString();
                if (string.IsNullOrEmpty(name))
                {
                    Logging.Warning($"No name available for Steam virtual controller {device.get_devpath().ToString()}");
                    return false;
                }

                if (!ParseSlotNumber(name, out slot))
                {
                    Logging.Warning($"Could not parse slot number for Steam virtual controller {name}");
                    return false;
                }

                return true;
            }
        }

        private static void EnsureLength<T>(ref T[] array, int length)
        {
            if (length > array.Length)
            {
                Array.Resize(ref array, length);
            }
        }

        public bool GetVirtualDeviceInfo(
            udev_device device,
            out SteamDeviceInfo info
        )
        {
            if (!IsVirtualController(device) ||
                !GetSlotNumber(device, out int slot))
            {
                info = default;
                return false;
            }

            EnsureLength(ref m_DeviceInfo, slot + 1);

            if (m_DeviceInfo[slot] == default)
            {
                Logging.Warning(
                    $"Info for virtual gamepad slot {slot + 1} has not been retrieved yet! " +
                    "Device probing should have been deferred until this was retrieved..."
                );
                info = default;
                return false;
            }

            info = m_DeviceInfo[slot];
            return true;
        }

        private void RefreshDeviceInfo()
        {
            Logging.Verbose("Refreshing Steam device info");

            for (int i = 0; i < m_DeviceInfo.Length; i++)
            {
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
                        EnsureLength(ref m_DeviceInfo, slot + 1);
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