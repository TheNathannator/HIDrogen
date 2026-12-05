using System;
using System.Collections.Generic;
using System.Text;
using HIDrogen.Controls;
using HIDrogen.Imports.Linux;
using HIDrogen.Utilities;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;

// TODO:
// - Optional mappings

namespace HIDrogen.Devices.LowLevel
{
    [Flags]
    public enum EvdevMappingOption
    {
        None = 0,

        Optional = 1 << 0,
        Noisy = 1 << 1,
        Synthetic = 1 << 2,
    }

    [Flags]
    public enum EvdevAxisOption
    {
        None = 0,

        /// <summary>
        /// The axis rests at its minimum value instead of its midpoint.
        /// </summary>
        Unsigned = 1 << 0,

        /// <summary>
        /// The axis range is inverted (i.e. swap min and max).
        /// </summary>
        Inverted = 1 << 1,
    }

    [Flags]
    public enum EvdevButtonAxisOption
    {
        None = 0,

        /// <summary>
        /// The axis range is inverted (i.e. swap min and max).
        /// </summary>
        Inverted = 1 << 0,
    }

    [Flags]
    public enum EvdevStickOption
    {
        None = 0,

        /// <summary>
        /// The X axis range is inverted (i.e. swap min and max).
        /// </summary>
        InvertX = 1 << 0,

        /// <summary>
        /// The Y axis range is inverted (i.e. swap min and max).
        /// </summary>
        InvertY = 1 << 1,
    }

    public struct EvdevControlMapping
    {
        public string path;
        public string displayName;
        public EvdevMappingOption options;

        public bool optional => (options & EvdevMappingOption.Optional) != 0;
        public bool noisy => (options & EvdevMappingOption.Noisy) != 0;
        public bool synthetic => (options & EvdevMappingOption.Synthetic) != 0;

        public static implicit operator EvdevControlMapping(string path)
        {
            return new EvdevControlMapping()
            {
                path = path,
            };
        }

        public static implicit operator EvdevControlMapping((string path, string displayName) m)
        {
            return new EvdevControlMapping()
            {
                path = m.path,
                displayName = m.displayName,
            };
        }
    }

#if UNITY_STANDALONE_LINUX // don't allocate mappings on non-Linux platforms
    public class EvdevDeviceMapping
#else
    public struct EvdevDeviceMapping
#endif
    {
#if UNITY_STANDALONE_LINUX
        internal readonly SortedDictionary<input_key_code, EvdevControlMapping> m_Keys
            = new SortedDictionary<input_key_code, EvdevControlMapping>();
        internal readonly SortedDictionary<input_abs_code, (EvdevControlMapping mapping, EvdevAxisOption options)> m_Abs
            = new SortedDictionary<input_abs_code, (EvdevControlMapping, EvdevAxisOption)>();
        internal readonly SortedDictionary<int, EvdevControlMapping> m_Hats
            = new SortedDictionary<int, EvdevControlMapping>();

        internal readonly SortedDictionary<input_abs_code, (EvdevControlMapping mapping, EvdevButtonAxisOption options)> m_AbsButtons
            = new SortedDictionary<input_abs_code, (EvdevControlMapping, EvdevButtonAxisOption)>();
        internal readonly SortedDictionary<input_abs_code, (EvdevControlMapping mapping, EvdevStickOption options)> m_AbsSticks
            = new SortedDictionary<input_abs_code, (EvdevControlMapping, EvdevStickOption)>();

        internal readonly SortedSet<input_key_code> m_IgnoredKeys = new SortedSet<input_key_code>();
        internal readonly SortedSet<input_abs_code> m_IgnoredAbs = new SortedSet<input_abs_code>();

        public EvdevDeviceMapping()
        {
        }

        private EvdevDeviceMapping(EvdevDeviceMapping other)
        {
            m_Keys = new SortedDictionary<input_key_code, EvdevControlMapping>(other.m_Keys);
            m_Abs = new SortedDictionary<input_abs_code, (EvdevControlMapping, EvdevAxisOption)>(other.m_Abs);
            m_Hats = new SortedDictionary<int, EvdevControlMapping>(other.m_Hats);

            m_AbsButtons = new SortedDictionary<input_abs_code, (EvdevControlMapping, EvdevButtonAxisOption)>(other.m_AbsButtons);
            m_AbsSticks = new SortedDictionary<input_abs_code, (EvdevControlMapping, EvdevStickOption)>(other.m_AbsSticks);

            m_IgnoredKeys = new SortedSet<input_key_code>(other.m_IgnoredKeys);
            m_IgnoredAbs = new SortedSet<input_abs_code>(other.m_IgnoredAbs);
        }
#endif

        public EvdevDeviceMapping Clone()
        {
#if UNITY_STANDALONE_LINUX
            return new EvdevDeviceMapping(this);
#else
            return new EvdevDeviceMapping();
#endif
        }

#if UNITY_STANDALONE_LINUX
        private void ValidateKey(input_key_code key)
        {
            if (m_Keys.ContainsKey(key) ||
                m_IgnoredKeys.Contains(key))
            {
                throw new ArgumentException($"A mapping for {key} has already been added.", nameof(key));
            }
        }

        private void ValidateAbs(input_abs_code abs)
        {
            if (m_Abs.ContainsKey(abs) ||
                m_AbsButtons.ContainsKey(abs) ||
                m_AbsSticks.ContainsKey(abs) ||
                m_IgnoredAbs.Contains(abs))
            {
                throw new ArgumentException($"An axis mapping for {abs} has already been added.", nameof(abs));
            }
        }

        private void ValidateHat(int hat)
        {
            if (hat < 0 || hat > 3)
            {
                throw new ArgumentOutOfRangeException(nameof(hat));
            }

            if (m_Hats.ContainsKey(hat))
            {
                throw new ArgumentException($"A mapping for {hat} has already been added.", nameof(hat));
            }
        }

        private void ValidateMapping(EvdevControlMapping mapping)
        {
            if (string.IsNullOrEmpty(mapping.path))
            {
                throw new ArgumentException(nameof(mapping), "Mapping must have a control path set.");
            }
        }
#endif

        public EvdevDeviceMapping WithKey(
            input_key_code key,
            EvdevControlMapping mapping
        )
        {
#if UNITY_STANDALONE_LINUX
            ValidateKey(key);
            ValidateMapping(mapping);

            m_Keys.Add(key, mapping);
#endif
            return this;
        }

        public EvdevDeviceMapping WithAbs(
            input_abs_code abs,
            EvdevControlMapping mapping,
            EvdevAxisOption options = EvdevAxisOption.None
        )
        {
#if UNITY_STANDALONE_LINUX
            ValidateAbs(abs);
            ValidateMapping(mapping);

            m_Abs.Add(abs, (mapping, options));
#endif
            return this;
        }

        public EvdevDeviceMapping WithHat(
            int hat,
            EvdevControlMapping mapping
        )
        {
#if UNITY_STANDALONE_LINUX
            ValidateHat(hat);
            ValidateMapping(mapping);

            m_Hats.Add(hat, mapping);
#endif
            return this;
        }

        public EvdevDeviceMapping WithAbsButton(
            input_abs_code abs,
            EvdevControlMapping mapping,
            EvdevButtonAxisOption options = EvdevButtonAxisOption.None
        )
        {
#if UNITY_STANDALONE_LINUX
            ValidateAbs(abs);
            ValidateMapping(mapping);

            m_AbsButtons.Add(abs, (mapping, options));
#endif
            return this;
        }

        public EvdevDeviceMapping WithStick(
            input_abs_code abs,
            EvdevControlMapping mapping,
            EvdevStickOption options = EvdevStickOption.None
        )
        {
#if UNITY_STANDALONE_LINUX
            ValidateAbs(abs);
            ValidateAbs(abs + 1); // The next abs needs to be available, as they will be paired together
            ValidateMapping(mapping);

            m_AbsSticks.Add(abs, (mapping, options));
            m_AbsSticks.Add(abs + 1, (mapping, options));
#endif
            return this;
        }

        public EvdevDeviceMapping WithOptionalKey(
            input_key_code key,
            EvdevControlMapping mapping
        )
        {
            mapping.options |= EvdevMappingOption.Optional;
            return WithKey(key, mapping);
        }

        public EvdevDeviceMapping WithOptionalAbs(
            input_abs_code abs,
            EvdevControlMapping mapping,
            EvdevAxisOption options = EvdevAxisOption.None
        )
        {
            mapping.options |= EvdevMappingOption.Optional;
            return WithAbs(abs, mapping, options);
        }

        public EvdevDeviceMapping WithOptionalHat(
            int hat,
            EvdevControlMapping mapping
        )
        {
            mapping.options |= EvdevMappingOption.Optional;
            return WithHat(hat, mapping);
        }

        public EvdevDeviceMapping WithIgnoredKey(input_key_code key)
        {
#if UNITY_STANDALONE_LINUX
            ValidateKey(key);
            m_IgnoredKeys.Add(key);
#endif
            return this;
        }

        public EvdevDeviceMapping WithIgnoredAbs(input_abs_code abs)
        {
#if UNITY_STANDALONE_LINUX
            ValidateAbs(abs);
            m_IgnoredAbs.Add(abs);
#endif
            return this;
        }

        public bool IsCompatible(EvdevCapabilities capabilities)
        {
#if UNITY_STANDALONE_LINUX
            // Both the supported inputs and the desired mappings are guaranteed to be sorted,
            // which we can take advantage of to avoid needless allocations of a hash set,
            // at the cost of less convenient checking of whether a mapping is supported.

            bool FindInput<T, TElement>(
                EvdevControlMapping mapping,
                T target,
                TElement[] values,
                ref int index,
                Func<TElement, T> getValue = null
            )
            {
                if (mapping.optional)
                {
                    // We don't care whether this input is actually present
                    return true;
                }

                if (getValue == null)
                {
                    if (typeof(TElement) != typeof(T))
                    {
                        throw new InvalidOperationException($"Cannot automatically compare {typeof(TElement)} and {typeof(T)}");
                    }

                    getValue = (e) => (T)(object)e;
                }

                // enums are not IComparable<TSelf>...
                var comparer = Comparer<T>.Default;

                while (index < values.Length && comparer.Compare(getValue(values[index]), target) < 0)
                {
                    index++;
                }

                return index < values.Length && comparer.Compare(getValue(values[index]), target) == 0;
            }

            int keyIndex = 0;
            foreach (var p in m_Keys)
            {
                var (key, mapping) = (p.Key, p.Value);
                if (!FindInput(mapping, key, capabilities.supportedKeys, ref keyIndex))
                {
                    EvdevLayoutFinder.LayoutMatchDebug($"- Missing key {key}");
                    return false;
                }
            }

            int absIndex = 0;
            foreach (var p in m_Abs)
            {
                var (abs, (mapping, options)) = (p.Key, p.Value);
                if (!FindInput(mapping, abs, capabilities.supportedAbs, ref absIndex, a => a.code))
                {
                    EvdevLayoutFinder.LayoutMatchDebug($"- Missing abs {abs}");
                    return false;
                }
            }

            keyIndex = 0;
            absIndex = 0;
            foreach (var p in m_Hats)
            {
                var (hat, mapping) = (p.Key, p.Value);
                if (hat < 0 || hat > 3)
                {
                    // invalid hat
                    EvdevLayoutFinder.LayoutMatchDebug($"- Invalid hat {hat}");
                    return false;
                }

                var absX = input_abs_code.ABS_HAT0X + (hat * 2);
                var absY = input_abs_code.ABS_HAT0Y + (hat * 2);

                if (FindInput(mapping, absX, capabilities.supportedAbs, ref absIndex, a => a.code) &&
                    FindInput(mapping, absY, capabilities.supportedAbs, ref absIndex, a => a.code))
                {
                    // present
                    continue;
                }

                if (hat == 0 &&
                    // Not all d-pad keys may be available, but we still
                    // make a hat from them so long as any of them are available
                    (FindInput(mapping, input_key_code.BTN_DPAD_UP, capabilities.supportedKeys, ref keyIndex) ||
                    FindInput(mapping, input_key_code.BTN_DPAD_DOWN, capabilities.supportedKeys, ref keyIndex) ||
                    FindInput(mapping, input_key_code.BTN_DPAD_LEFT, capabilities.supportedKeys, ref keyIndex) ||
                    FindInput(mapping, input_key_code.BTN_DPAD_RIGHT, capabilities.supportedKeys, ref keyIndex))
                )
                {
                    // present
                    continue;
                }

                // missing
                EvdevLayoutFinder.LayoutMatchDebug($"- Missing hat {hat}");
                return false;
            }

            absIndex = 0;
            foreach (var p in m_AbsButtons)
            {
                var (abs, (mapping, options)) = (p.Key, p.Value);
                if (!FindInput(mapping, abs, capabilities.supportedAbs, ref absIndex, a => a.code))
                {
                    EvdevLayoutFinder.LayoutMatchDebug($"- Missing abs {abs}");
                    return false;
                }
            }

            absIndex = 0;
            foreach (var p in m_AbsSticks)
            {
                var (abs, (mapping, options)) = (p.Key, p.Value);
                if (!FindInput(mapping, abs, capabilities.supportedAbs, ref absIndex, a => a.code))
                {
                    EvdevLayoutFinder.LayoutMatchDebug($"- Missing abs {abs}");
                    return false;
                }
            }

            return true;
#else
            return false;
#endif
        }
    }

#if UNITY_STANDALONE_LINUX
    internal class EvdevLayoutBuilder
    {
        private static readonly StringBuilder s_StringBuilder = new StringBuilder();

        private static readonly (string prefix, string suffix)[] s_KeyDisplayNameFixes =
        {
            ("KEY_", "_KEY"),
            ("BTN_", "_BUTTON"),
        };

        private static readonly (string prefix, string suffix)[] s_AbsDisplayNameFixes =
        {
            ("ABS_", ""),
        };

        public string layoutName;
        public string layoutDisplayName;
        public string baseLayout;
        public EvdevCapabilities capabilities;
        public EvdevDeviceMapping mappings;

        private readonly HashSet<input_key_code> m_AvailableKeys = new HashSet<input_key_code>();
        private readonly HashSet<input_abs_code> m_AvailableAbs = new HashSet<input_abs_code>();

        private int m_HatCount;

        public InputControlLayout Build()
        {
            // Builders are persistent, make sure to reset any state here
            m_HatCount = 0;
            m_AvailableKeys.Clear();
            m_AvailableAbs.Clear();

            var builder = new InputControlLayout.Builder()
            {
                name = layoutName,
                displayName = layoutDisplayName,
                extendsLayout = baseLayout,
                stateFormat = EvdevDefinitions.InputFormat,
            };

            foreach (var key in capabilities.supportedKeys)
            {
                if (mappings == null || !mappings.m_IgnoredKeys.Contains(key))
                {
                    m_AvailableKeys.Add(key);
                }
            }

            foreach (var abs in capabilities.supportedAbs)
            {
                if (mappings == null || !mappings.m_IgnoredAbs.Contains(abs.code))
                {
                    m_AvailableAbs.Add(abs.code);
                }
            }

            // Controls are laid out in the following order:
            // - Keys
            // - Abs
            // - Rel

            for (int keyIndex = 0; keyIndex < capabilities.supportedKeys.Length; keyIndex++)
            {
                var key = capabilities.supportedKeys[keyIndex];
                if (m_AvailableKeys.Contains(key))
                {
                    MakeKeyControl(builder, keyIndex);
                    m_AvailableKeys.Remove(key);
                }
            }

            int keyEndBit = NumberUtils.AlignToMultiple(capabilities.supportedKeys.Length, 8);
            // Align for axis values
            int absStartByte = NumberUtils.AlignToMultiple(keyEndBit / 8, sizeof(int));

            for (int absIndex = 0; absIndex < capabilities.supportedAbs.Length; absIndex++)
            {
                var abs = capabilities.supportedAbs[absIndex];
                if (m_AvailableAbs.Contains(abs.code))
                {
                    MakeAbsControl(builder, absIndex, absStartByte);
                    m_AvailableAbs.Remove(abs.code);
                }
            }

            // TODO: rel controls

            return builder.Build();
        }

        private void MakeKeyControl(InputControlLayout.Builder builder, int keyIndex)
        {
            var key = capabilities.supportedKeys[keyIndex];

            // D-pad buttons are grouped together regardless of if they're all available,
            // but only when encountering the first one that isn't explicitly mapped
            if (key.IsDpadKey() && IsKeyAvailable(key))
            {
                // Group d-pad buttons
                MakeDpadControl(builder, keyIndex);
                return;
            }

            var mapping = new EvdevControlMapping()
            {
                path = ToControlPath(key),
                displayName = ToDisplayName(key),
            };
            if (mappings != null && mappings.m_Keys.TryGetValue(key, out var buttonMapping))
            {
                mapping = buttonMapping;
            }

            AddControl(builder, mapping)
                .WithLayout("Button")
                .WithFormat(InputStateBlock.FormatBit)
                .WithByteOffset(GetKeyByteOffset(keyIndex))
                .WithBitOffset(GetKeyBitOffset(keyIndex));
        }

        private void MakeAbsControl(InputControlLayout.Builder builder, int absIndex, int absStartByte)
        {
            var abs = capabilities.supportedAbs[absIndex];

            if (abs.code.IsHatX() &&
                IsDigitalHat(absIndex) &&
                // Only group hats if both axes are available
                IsAbsAvailable(abs.code) &&
                IsAbsAvailable(abs.code + 1))
            {
                // Group hat axes
                MakeHatControl(builder, absIndex, absStartByte);
                return;
            }

            if (mappings != null && mappings.m_AbsSticks.ContainsKey(abs.code))
            {
                MakeStickControl(builder, absIndex, absStartByte);
                return;
            }

            int zero = GetAbsZeroPoint(abs.info);
            int min = abs.info.minimum;
            int max = abs.info.maximum;

            // Invert Y axes, except for hats since their non-hat usages are typically not inverted
            if (abs.code.IsAxisY() /* || abs.IsHatY() */)
            {
                (min, max) = (max, min);
            }

            string layout = IntegerAxisControl.LayoutName;
            string parameters = $"zeroPoint={zero},minValue={min},maxValue={max}";
            var mapping = new EvdevControlMapping()
            {
                path = ToControlPath(abs.code),
                displayName = ToDisplayName(abs.code),
            };
            if (mappings != null)
            {
                if (mappings.m_Abs.TryGetValue(abs.code, out var a))
                {
                    if ((a.options & EvdevAxisOption.Inverted) != 0)
                    {
                        (min, max) = (max, min);
                    }

                    // apply this *after* inversion to simplify logic
                    if ((a.options & EvdevAxisOption.Unsigned) != 0)
                    {
                        zero = min;
                    }

                    mapping = a.mapping;
                    parameters = $"zeroPoint={zero},minValue={min},maxValue={max}";
                }
                else if (mappings.m_AbsButtons.TryGetValue(abs.code, out var b))
                {
                    if ((b.options & EvdevButtonAxisOption.Inverted) != 0)
                    {
                        (min, max) = (max, min);
                    }

                    mapping = b.mapping;
                    layout = IntegerButtonControl.LayoutName;
                    parameters = $"minValue={min},maxValue={max}";
                }
            }

            AddControl(builder, mapping)
                .WithLayout(layout)
                .WithParameters(parameters)
                .WithFormat(InputStateBlock.FormatInt)
                .WithByteOffset(GetAbsByteOffset(absStartByte, absIndex))
                .WithBitOffset(0);
        }

        private void MakeDpadControl(InputControlLayout.Builder builder, int keyIndex)
        {
            const int totalKeyCount = 4;

            uint keyCount = 0;
            for (int i = keyIndex; i < capabilities.supportedKeys.Length; i++)
            {
                // D-pad keys are sequential; bail when we see something else
                if (!capabilities.supportedKeys[i].IsDpadKey())
                {
                    break;
                }

                keyCount++;
            }

            AddHatControl(builder, out string dpadRoot)
                .WithFormat(InputStateBlock.FormatBit)
                .WithByteOffset(GetKeyByteOffset(keyIndex))
                .WithBitOffset(GetKeyBitOffset(keyIndex))
                .WithSizeInBits(keyCount);

            for (int d = 0; d < totalKeyCount; d++)
            {
                var dpadKey = input_key_code.BTN_DPAD_UP + d;

                int dpadKeyIndex = -1;
                if (IsKeyAvailable(dpadKey))
                {
                    for (int i = keyIndex; i < capabilities.supportedKeys.Length; i++)
                    {
                        var key = capabilities.supportedKeys[i];
                        if (!key.IsDpadKey())
                        {
                            break;
                        }

                        if (key == dpadKey)
                        {
                            dpadKeyIndex = i;
                            break;
                        }
                    }
                }

                string path;
                switch (dpadKey)
                {
                    case input_key_code.BTN_DPAD_UP: path = $"{dpadRoot}/up"; break;
                    case input_key_code.BTN_DPAD_DOWN: path = $"{dpadRoot}/down"; break;
                    case input_key_code.BTN_DPAD_LEFT: path = $"{dpadRoot}/left"; break;
                    case input_key_code.BTN_DPAD_RIGHT: path = $"{dpadRoot}/right"; break;
                    default: throw new Exception($"{dpadKey} is not a d-pad key");
                }

                if (dpadKeyIndex >= 0)
                {
                    builder.AddControl(path)
                        .WithLayout("Button")
                        .WithFormat(InputStateBlock.FormatBit)
                        // Byte offset is relative to the parent control
                        .WithByteOffset(GetKeyByteOffset(dpadKeyIndex) - GetKeyByteOffset(keyIndex))
                        // Bit offset is not, however
                        .WithBitOffset(GetKeyBitOffset(dpadKeyIndex))
                        .WithSizeInBits(1);

                    // Consume key bit
                    m_AvailableKeys.Remove(dpadKey);
                }
                else
                {
                    // Not all 4 d-pad directions are guaranteed to be present from evdev, but
                    // d-pad controls will always have all 4 directions regardless of if we specify
                    // them here. The input system does not provide a way of making a control
                    // "dead" or inactive, so we need a workaround to emulate such behavior.
                    //
                    // We set the scale of the button control to 0 to effectively disable it, such
                    // that it always reports 0. Additionally, although this isn't *strictly*
                    // necessary to my knowledge, we ensure the position of the control is within
                    // the bounds of the parent d-pad control by moving it to the start; otherwise
                    // the default bit offsets supplied by the d-pad control will be used instead.
                    builder.AddControl(path)
                        .WithLayout("Button")
                        .WithParameters("scale,scaleFactor=0")
                        .WithFormat(InputStateBlock.FormatBit)
                        .WithByteOffset(0)
                        .WithBitOffset(GetKeyBitOffset(keyIndex))
                        .WithSizeInBits(1);
                }
            }

            // Both d-pad buttons and hat 0 may be specified as supported at the same time;
            // prefer the buttons over the hat axes (but make sure to respect mapping overrides)
            if (IsAbsAvailable(input_abs_code.ABS_HAT0X))
            {
                m_AvailableAbs.Remove(input_abs_code.ABS_HAT0X);
            }

            if (IsAbsAvailable(input_abs_code.ABS_HAT0Y))
            {
                m_AvailableAbs.Remove(input_abs_code.ABS_HAT0Y);
            }
        }

        private void MakeHatControl(InputControlLayout.Builder builder, int absIndex, int absStartByte)
        {
            const int absCount = 2;

            AddHatControl(builder, out string hatRoot)
                .WithByteOffset(GetAbsByteOffset(absStartByte, absIndex))
                .WithSizeInBits(absCount * sizeof(int) * 8);

            for (int i = 0; i < absCount; i++)
            {
                var abs = capabilities.supportedAbs[absIndex + i];

                string positive = i == 0 ? "right" : "up";
                string negative = i == 0 ? "left" : "down";

                int zero = GetAbsZeroPoint(abs.info);
                int min = abs.info.minimum;
                int max = abs.info.maximum;

                // Y axis is inverted
                if (abs.code.IsHatY())
                {
                    (min, max) = (max, min);
                }

                builder.AddControl($"{hatRoot}/{positive}")
                    .WithLayout(IntegerButtonControl.LayoutName)
                    .WithParameters($"minValue={zero},maxValue={max}")
                    .WithFormat(InputStateBlock.FormatInt)
                    .WithByteOffset(GetAbsByteOffset(0, i)) // no absStartByte or absIndex, this is relative to the parent
                    .WithBitOffset(0);

                builder.AddControl($"{hatRoot}/{negative}")
                    .WithLayout(IntegerButtonControl.LayoutName)
                    .WithParameters($"minValue={zero},maxValue={min}")
                    .WithFormat(InputStateBlock.FormatInt)
                    .WithByteOffset(GetAbsByteOffset(0, i)) // no absStartByte or absIndex, this is relative to the parent
                    .WithBitOffset(0);
            }

            // Consume abs bits
            m_AvailableAbs.Remove(capabilities.supportedAbs[absIndex].code);
            m_AvailableAbs.Remove(capabilities.supportedAbs[absIndex + 1].code);
        }

        private void MakeStickControl(InputControlLayout.Builder builder, int absIndex, int absStartByte)
        {
            const int absCount = 2;

            var (mapping, options) = mappings.m_AbsSticks[capabilities.supportedAbs[absIndex].code];

            string stickRoot = mapping.path;
            AddControl(builder, mapping)
                .WithLayout("Stick")
                .WithByteOffset(GetAbsByteOffset(absStartByte, absIndex))
                .WithSizeInBits(absCount * sizeof(int) * 8);

            for (int i = 0; i < 2; i++)
            {
                var abs = capabilities.supportedAbs[absIndex + i];

                string axis = i == 0 ? "x" : "y";
                string positive = i == 0 ? "right" : "up";
                string negative = i == 0 ? "left" : "down";

                int zero = GetAbsZeroPoint(abs.info);
                int min = abs.info.minimum;
                int max = abs.info.maximum;

                // Invert Y axes naturally
                bool naturallyInverted = abs.code.IsAxisY() || abs.code.IsHatY();

                bool configuredInverted = i == 0
                    ? (options & EvdevStickOption.InvertX) != 0
                    : (options & EvdevStickOption.InvertY) != 0;

                if (naturallyInverted ^ configuredInverted)
                {
                    (min, max) = (max, min);
                }

                builder.AddControl($"{stickRoot}/{axis}")
                    .WithLayout(IntegerAxisControl.LayoutName)
                    .WithParameters($"zeroPoint={zero},minValue={min},maxValue={max}")
                    .WithFormat(InputStateBlock.FormatInt)
                    .WithByteOffset(GetAbsByteOffset(0, i)) // no absStartByte or absIndex, this is relative to the parent
                    .WithBitOffset(0);

                builder.AddControl($"{stickRoot}/{positive}")
                    .WithLayout(IntegerButtonControl.LayoutName)
                    .WithParameters($"minValue={zero},maxValue={max}")
                    .WithFormat(InputStateBlock.FormatInt)
                    .WithByteOffset(GetAbsByteOffset(0, i)) // no absStartByte or absIndex, this is relative to the parent
                    .WithBitOffset(0);

                builder.AddControl($"{stickRoot}/{negative}")
                    .WithLayout(IntegerButtonControl.LayoutName)
                    .WithParameters($"minValue={zero},maxValue={min}")
                    .WithFormat(InputStateBlock.FormatInt)
                    .WithByteOffset(GetAbsByteOffset(0, i)) // no absStartByte or absIndex, this is relative to the parent
                    .WithBitOffset(0);
            }

            // Consume abs bits
            m_AvailableAbs.Remove(capabilities.supportedAbs[absIndex].code);
            m_AvailableAbs.Remove(capabilities.supportedAbs[absIndex + 1].code);
        }

        private InputControlLayout.Builder.ControlBuilder AddControl(InputControlLayout.Builder builder, EvdevControlMapping mapping)
        {
            return builder.AddControl(mapping.path)
                .WithDisplayName(mapping.displayName)
                .IsNoisy(mapping.noisy)
                .IsSynthetic(mapping.synthetic);
        }

        private InputControlLayout.Builder.ControlBuilder AddHatControl(
            InputControlLayout.Builder builder,
            out string rootPath
        )
        {
            int hatIndex = m_HatCount;
            m_HatCount++;

            if (mappings == null || !mappings.m_Hats.TryGetValue(hatIndex, out var mapping))
            {
                mapping = new EvdevControlMapping()
                {
                    path = $"dpad{hatIndex + 1}",
                    displayName = $"D-pad {hatIndex + 1}",
                };
            }

            rootPath = mapping.path;

            return AddControl(builder, mapping)
                .WithLayout("Dpad")
                .WithUsages(CommonUsages.Hatswitch);
        }

        private bool IsKeyAvailable(input_key_code key)
        {
            if (mappings != null && mappings.m_Keys.ContainsKey(key))
            {
                return false;
            }

            return m_AvailableKeys.Contains(key);
        }

        private bool IsAbsAvailable(input_abs_code abs)
        {
            if (mappings != null &&
                (mappings.m_Abs.ContainsKey(abs) ||
                mappings.m_AbsButtons.ContainsKey(abs) ||
                mappings.m_AbsSticks.ContainsKey(abs)))
            {
                return false;
            }

            return m_AvailableAbs.Contains(abs);
        }

        private uint GetKeyByteOffset(int keyIndex)
        {
            return (uint)(keyIndex / 8);
        }

        private uint GetKeyBitOffset(int keyIndex)
        {
            return (uint)(keyIndex % 8);
        }

        private uint GetAbsByteOffset(int absStartByte, int absIndex)
        {
            return (uint)(absStartByte + (absIndex * sizeof(int)));
        }

        private int GetAbsZeroPoint(input_absinfo absInfo)
        {
            // Some devices have axes with a non-zero midpoint but a minimum value of 0
            // (e.g. PlayStation controllers with a range of 0-255 and rest point at 128),
            // so we have to assume the midpoint is the correct zero point
            return absInfo.minimum + (absInfo.maximum - absInfo.minimum) / 2;
        }

        // Based on SDL's digital hat guesses
        // https://github.com/libsdl-org/SDL/blob/9e9051c17cb2d6f8436687036e56e435733723a3/src/joystick/linux/SDL_sysjoystick.c#L1178
        private bool IsDigitalHat(int absIndex)
        {
            var absX = capabilities.supportedAbs[absIndex];
            var absY = capabilities.supportedAbs[absIndex + 1];

            if (!absX.code.IsHatX() || !absY.code.IsHatY())
            {
                return false;
            }

            // If both axes are constrained to [-1, 1], they're definitely digital
            if (absX.info.minimum == -1 && absX.info.maximum == 1 &&
                absY.info.minimum == -1 && absY.info.maximum == 1)
            {
                return true;
            }

            // If both axes lack fuzz, flat, and resolution, they're probably digital
            if (absX.info.fuzz == 0 && absX.info.flat == 0 && absX.info.resolution == 0 &&
                absY.info.fuzz == 0 && absY.info.flat == 0 && absY.info.resolution == 0)
            {
                return true;
            }

            // Otherwise, treat them as analog
            return false;
        }

        private static string ToControlPath(input_key_code key)
        {
            switch (key)
            {
                // Use ABCXYZ names for generic input mappings
                case input_key_code_alt.BTN_A: return "btnA";
                case input_key_code_alt.BTN_B: return "btnB";
                case input_key_code_alt.BTN_X: return "btnX";
                case input_key_code_alt.BTN_Y: return "btnY";
            }

            string name = key.ToString();

            if (NumberUtils.TryParseIntegerI32(name, out _))
            {
                // Undefined key code
                return $"key{name}";
            }

            return ToCamelCase(name);
        }

        private static string ToDisplayName(input_key_code key)
        {
            switch (key)
            {
                // Use ABCXYZ names for generic input mappings
                case input_key_code_alt.BTN_A: return "A Button";
                case input_key_code_alt.BTN_B: return "B Button";
                case input_key_code_alt.BTN_X: return "X Button";
                case input_key_code_alt.BTN_Y: return "Y Button";
            }

            string name = key.ToString();

            if (NumberUtils.TryParseIntegerI32(name, out _))
            {
                // Undefined key code
                return $"Key {name}";
            }

            return ToDisplayName(name, s_KeyDisplayNameFixes);
        }

        private static string ToControlPath(input_abs_code abs)
        {
            string name = abs.ToString();

            if (NumberUtils.TryParseIntegerI32(name, out _))
            {
                // Undefined abs code
                return $"abs{name}";
            }

            return ToCamelCase(name);
        }

        private static string ToDisplayName(input_abs_code abs)
        {
            string name = abs.ToString();

            if (NumberUtils.TryParseIntegerI32(name, out _))
            {
                // Undefined abs code
                return $"Abs {name}";
            }

            return ToDisplayName(name, s_AbsDisplayNameFixes);
        }

        private static string ToCamelCase(string name)
        {
            s_StringBuilder.Clear();

            bool upper = false;
            foreach (char c in name)
            {
                if (c == '_')
                {
                    upper = true;
                    // skip underscores
                }
                else if (char.IsNumber(c))
                {
                    upper = true;
                    s_StringBuilder.Append(c);
                }
                else if (char.IsLetter(c))
                {
                    s_StringBuilder.Append(upper ? char.ToUpper(c) : char.ToLower(c));
                    upper = false;
                }
                else
                {
                    s_StringBuilder.Append(c);
                }
            }

            return s_StringBuilder.ToString();
        }

        private static string ToDisplayName(string name, (string prefix, string suffix)[] fixes)
        {
            foreach (var (prefix, suffix) in fixes)
            {
                if (name.StartsWith(prefix))
                {
                    name = name.Substring(prefix.Length) + suffix;
                }
            }

            s_StringBuilder.Clear();

            bool upper = true;
            foreach (char c in name)
            {
                if (c == '_')
                {
                    upper = true;
                    s_StringBuilder.Append(' ');
                }
                else if (char.IsNumber(c))
                {
                    upper = true;
                    s_StringBuilder.Append(c);
                    s_StringBuilder.Append(' ');
                }
                else if (char.IsLetter(c))
                {
                    s_StringBuilder.Append(upper ? char.ToUpper(c) : char.ToLower(c));
                    upper = false;
                }
                else
                {
                    s_StringBuilder.Append(c);
                }
            }

            return s_StringBuilder.ToString();
        }
    }
#endif
}
