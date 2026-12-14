using System;
using HIDrogen.LowLevel;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine.InputSystem.LowLevel;

namespace HIDrogen
{
    internal sealed class CustomInputBuffer : IDisposable
    {
        public struct SwapScope : IDisposable
        {
            private readonly SlimEventBuffer m_Buffer;
            private SlimEventBuffer.Enumerator m_Enumerator;

            public InputEventPtr Current => m_Enumerator.Current;

            public SwapScope(SlimEventBuffer buffer)
            {
                m_Buffer = buffer;
                m_Enumerator = buffer.GetEnumerator();
            }

            public SwapScope GetEnumerator() => this;

            public bool MoveNext() => m_Enumerator.MoveNext();

            public void Dispose()
            {
                m_Buffer.Reset();
            }
        }

        // We use a custom buffering implementation because the built-in implementation is
        // not friendly to managed threads, despite what the docs for InputSystem.QueueEvent/QueueStateEvent
        // may claim, so we need to flush events on the main thread.
        private readonly SlimEventBuffer[] m_EventBuffers = new SlimEventBuffer[2];
        private volatile int m_CurrentBuffer = 0;

        public CustomInputBuffer()
        {
            for (int i = 0; i < m_EventBuffers.Length; i++)
            {
                m_EventBuffers[i] = new SlimEventBuffer();
            }
        }

        public void Dispose()
        {
            for (int i = 0; i < m_EventBuffers.Length; i++)
            {
                m_EventBuffers[i].Dispose();
                m_EventBuffers[i] = null;
            }
        }

        public SwapScope SwapBuffer()
        {
            SlimEventBuffer buffer;
            lock (m_EventBuffers)
            {
                buffer = m_EventBuffers[m_CurrentBuffer];
                m_CurrentBuffer = (m_CurrentBuffer + 1) % m_EventBuffers.Length;
            }

            return new SwapScope(buffer);
        }

        public unsafe void QueueEvent(InputEventPtr eventPtr)
        {
            lock (m_EventBuffers)
            {
                m_EventBuffers[m_CurrentBuffer].AppendEvent(eventPtr);
            }
        }

        public unsafe void QueueEvent<TEvent>(ref TEvent inputEvent)
            where TEvent : struct, IInputEventTypeInfo
        {
            QueueEvent((InputEvent*)UnsafeUtility.AddressOf(ref inputEvent));
        }
    }
}
