// SPDX-License-Identifier: GPL-3.0-only
#if !NET8_0_OR_GREATER
namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// net48 下 record / init 访问器所需的编译器垫片（net8 由 BCL 提供）。
    /// 仅补齐类型定义，不参与任何运行时逻辑。
    /// </summary>
    internal static class IsExternalInit
    {
    }
}
#endif
