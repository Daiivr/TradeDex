using System;
using System.ComponentModel;

namespace SysBot.Pokemon.Localization;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Class)]
public sealed class ResourceDescriptionAttribute(string key) : DescriptionAttribute(key)
{
    public override string Description => AppLocalization.Get(base.Description);
}

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Class)]
public sealed class ResourceDisplayNameAttribute(string key) : DisplayNameAttribute(key)
{
    public override string DisplayName => AppLocalization.Get(base.DisplayName);
}
