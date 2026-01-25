using System;

namespace Lightsaber
{
    [AttributeUsage(AttributeTargets.Constructor | AttributeTargets.Method)]
    public class ReloadableAttribute : Attribute { }
}

