// C# 15 union contract types for the .NET 10 backend target.
// .NET 11 supplies these types in its reference assemblies.
#if NET10_0
using System;

namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false)]
    public sealed class UnionAttribute : Attribute
    {
    }

    public interface IUnion
    {
        object? Value { get; }
    }
}
#endif
