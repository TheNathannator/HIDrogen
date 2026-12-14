using System;
using System.Reflection;
using UnityEngine.InputSystem.HID;
using UnityEngine.InputSystem.Utilities;

namespace HIDrogen.Devices.LowLevel
{
    internal static class HidDefinitions
    {
        public const string InterfaceName = "HID";
        public static readonly FourCC InputFormat = new FourCC('H', 'I', 'D');
        public static readonly FourCC OutputFormat = new FourCC('H', 'I', 'D', 'O');

        // Get built-in HID descriptor parsing so we don't have to implement our own
        private delegate bool HIDParser_ParseReportDescriptorArray(
            byte[] buffer,
            ref HID.HIDDeviceDescriptor deviceDescriptor
        );

        private unsafe delegate bool HIDParser_ParseReportDescriptorPtr(
            byte* bufferPtr,
            int bufferLength,
            ref HID.HIDDeviceDescriptor deviceDescriptor
        );

        private static readonly HIDParser_ParseReportDescriptorArray s_ParseReportDescriptorArray =
            (HIDParser_ParseReportDescriptorArray)
            typeof(HID).Assembly
            .GetType("UnityEngine.InputSystem.HID.HIDParser")
            .GetMethod(
                "ParseReportDescriptor",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                null,
                new Type[]
                {
                    typeof(byte).MakeArrayType(),
                    typeof(int),
                    typeof(HID.HIDDeviceDescriptor).MakeByRefType()
                },
                null
            )
            .CreateDelegate(typeof(HIDParser_ParseReportDescriptorArray));

        private static readonly HIDParser_ParseReportDescriptorPtr s_ParseReportDescriptorPtr =
            (HIDParser_ParseReportDescriptorPtr)
            typeof(HID).Assembly
            .GetType("UnityEngine.InputSystem.HID.HIDParser")
            .GetMethod(
                "ParseReportDescriptor",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                null,
                new Type[]
                {
                    typeof(byte).MakePointerType(),
                    typeof(int),
                    typeof(HID.HIDDeviceDescriptor).MakeByRefType()
                },
                null
            )
            .CreateDelegate(typeof(HIDParser_ParseReportDescriptorPtr));

        public static bool ParseReportDescriptor(byte[] buffer, ref HID.HIDDeviceDescriptor deviceDescriptor)
        {
            return s_ParseReportDescriptorArray(buffer, ref deviceDescriptor);
        }

        public static unsafe bool ParseReportDescriptor(byte* bufferPtr, int bufferLength, ref HID.HIDDeviceDescriptor deviceDescriptor)
        {
            return s_ParseReportDescriptorPtr(bufferPtr, bufferLength, ref deviceDescriptor);
        }
    }
}
