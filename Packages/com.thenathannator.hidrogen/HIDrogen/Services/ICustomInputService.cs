using System;

namespace HIDrogen
{
    internal interface ICustomInputService : IDisposable
    {
        void Start();
        void LateStart();
        void Stop();
        void Update();
    }
}