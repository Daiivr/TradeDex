using System;
using System.Collections.Generic;

namespace SysBot.Base;

public static class EchoUtil
{
    public static readonly List<Action<string>> Forwarders = [];

    public static void Echo(string message)
    {
        foreach (var fwd in Forwarders)
        {
            try
            {
                fwd(message);
            }
            catch (Exception ex)
            {
                LogUtil.LogInfoLocalized(global::SysBot.Base.BaseText.Format(global::SysBot.Base.BaseMessageKeys.ExcepciOcurriMientrasSeIntentaba_9DD3E83370, new object?[] { ex, message, fwd }), "Echo");
                LogUtil.LogSafe(ex, "Echo");
            }
        }
        LogUtil.LogInfo(message, "Echo");
    }
}
