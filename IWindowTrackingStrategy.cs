using System;

namespace ProfileHop
{
    public interface IWindowTrackingStrategy
    {
        void Start(Action<uint> onActiveWindowChanged);
        void Stop();
    }
}
