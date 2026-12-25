using PKHeX.Core;
using SysBot.Base;
using SysBot.Pokemon.Localization;
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;

// ReSharper disable AutoPropertyCanBeMadeGetOnly.Global

namespace SysBot.Pokemon;

public class StreamSettings
{
    private const string Operation = nameof(Operation);

    private static readonly byte[] BlackPixel = // 1x1 black pixel
    [
        0x42, 0x4D, 0x3A, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x36, 0x00, 0x00, 0x00, 0x28, 0x00,
        0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x00,
        0x00, 0x00, 0x01, 0x00, 0x18, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x04, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        0x00, 0x00,
    ];

    public static Action<PKM, string>? CreateSpriteFile { get; set; }

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.FormatoParaMostrarLasOperaciones_8FEAD54094)]
    public string CompletedTradesFormat { get; set; } = "Completed Trades: {0}";

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CopiaElArchivoDeBloqueo_F1A4659F57)]
    public bool CopyImageFile { get; set; } = true;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.GenerarActivosContinuosElApagado_878773B98F)]
    public bool CreateAssets { get; set; }

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CreeUnArchivoQueIndique_1EE84088F1)]
    public bool CreateCompletedTrades { get; set; } = true;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CrearUnArchivoQueEnumere_37EEC90DF3)]
    public bool CreateEstimatedTime { get; set; } = true;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.GenereUnaListaDeLas_71C69FB3FA)]
    public bool CreateOnDeck { get; set; } = true;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.GenerarUnaListaDePersonas_B607A38021)]
    public bool CreateOnDeck2 { get; set; } = true;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.GenereDetallesDeInicioDe_916F030E8A)]
    public bool CreateTradeStart { get; set; } = true;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.GenereDetallesDeInicioDe_30E097AD2D)]
    public bool CreateTradeStartSprite { get; set; } = true;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.GenereUnaListaDePersonas_3D88ED25B4)]
    public bool CreateUserList { get; set; } = true;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CreeUnArchivoQueIndique_19D34436EA)]
    public bool CreateUsersInQueue { get; set; } = true;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CreeUnArchivoQueEnumere_4CE349D75C)]
    public bool CreateWaitedTime { get; set; } = true;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.FormatoParaMostrarLaMarca_9725023633)]
    public string EstimatedFulfillmentFormat { get; set; } = @"hh\:mm\:ss";

    // Estimated Time
    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.FormatoParaMostrarElTiempo_2000B765DF)]
    public string EstimatedTimeFormat { get; set; } = "Estimated time: {0:F1} minutes";

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.FormatoParaMostrarLaLista_1FB847766C)]
    public string OnDeckFormat { get; set; } = "(ID {0}) - {3}";

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.FormatoParaMostrarLaLista_E4652C6B70)]
    public string OnDeckFormat2 { get; set; } = "(ID {0}) - {3}";

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SeparadorParaDividirLaLista_D9BCA661FD)]
    public string OnDeckSeparator { get; set; } = "\n";

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SeparadorParaDividirLaLista_841E0E4892)]
    public string OnDeckSeparator2 { get; set; } = "\n";

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeUsuariosDisponiblesPara_5F5FC4133A)]
    public int OnDeckSkip { get; set; }

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeUsuariosEnCubierta_A0A31C5AB0)]
    public int OnDeckSkip2 { get; set; }

    // On Deck
    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeUsuariosMostrarEn_8AC91DC307)]
    public int OnDeckTake { get; set; } = 5;

    // On Deck 2
    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeUsuariosQueSe_DAE2738AB6)]
    public int OnDeckTake2 { get; set; } = 5;

    // TradeCodeBlock
    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.NombreDelArchivoFuenteDe_947F181CDB)]
    public string TradeBlockFile { get; set; } = string.Empty;

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.NombreDelArchivoDeDestino_06EB9A9E66)]
    public string TradeBlockFormat { get; set; } = "block_{0}.png";

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.FormatoParaMostrarLosDetalles_6C7CDC6CDA)]
    public string TrainerTradeStart { get; set; } = "(ID {0}) {1}";

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.FormatoParaMostrarLaLista_358E9CE734)]
    public string UserListFormat { get; set; } = "(ID {0}) - {3}";

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SeparadorParaDividirLaLista_83834D56A3)]
    public string UserListSeparator { get; set; } = ", ";

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeUsuariosSaltarEn_B08F8F7849)]
    public int UserListSkip { get; set; }

    // User List
    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeUsuariosMostrarEn_994C0FAA22)]
    public int UserListTake { get; set; } = -1;

    // Users in Queue
    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.FormatoParaMostrarLosUsuarios_1653ADEFC5)]
    public string UsersInQueueFormat { get; set; } = "Users in Queue: {0}";

    // Waited Time
    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.FormatoParaMostrarElTiempo_D2E92CF1FB)]
    public string WaitedTimeFormat { get; set; } = @"hh\:mm\:ss";

    public void EndEnterCode(PokeRoutineExecutorBase b)
    {
        try
        {
            var file = GetBlockFileName(b);
            if (File.Exists(file))
                File.Delete(file);
        }
        catch (Exception e)
        {
            LogUtil.LogError(e.Message, nameof(StreamSettings));
        }
    }

    public void IdleAssets(PokeRoutineExecutorBase b)
    {
        if (!CreateAssets)
            return;

        try
        {
            foreach (var file in Directory.EnumerateFiles(Directory.GetCurrentDirectory(), "*", SearchOption.TopDirectoryOnly))
            {
                if (file.Contains(b.Connection.Name))
                    File.Delete(file);
            }

            if (CreateWaitedTime)
                File.WriteAllText("waited.txt", "00:00:00");
            if (CreateEstimatedTime)
            {
                File.WriteAllText("estimatedTime.txt", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.EstimatedTimeMinutes_0FA314E244));
                File.WriteAllText("estimatedTimestamp.txt", "");
            }
            if (CreateOnDeck)
                File.WriteAllText("ondeck.txt", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.Waiting_AA14B4FE7C));
            if (CreateOnDeck2)
                File.WriteAllText("ondeck2.txt", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.QueueIsEmpty_121935A329));
            if (CreateUserList)
                File.WriteAllText("users.txt", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.None_80F3488FBE));
            if (CreateUsersInQueue)
                File.WriteAllText("queuecount.txt", global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.UsersInQueue_6F04F5C186));
        }
        catch (Exception e)
        {
            LogUtil.LogError(e.Message, nameof(StreamSettings));
        }
    }

    public void StartEnterCode(PokeRoutineExecutorBase b)
    {
        if (!CreateAssets)
            return;

        try
        {
            var file = GetBlockFileName(b);
            if (CopyImageFile && File.Exists(TradeBlockFile))
                File.Copy(TradeBlockFile, file);
            else
                File.WriteAllBytes(file, BlackPixel);
        }
        catch (Exception e)
        {
            LogUtil.LogError(e.Message, nameof(StreamSettings));
        }
    }

    // Completed Trades
    public void StartTrade<T>(PokeRoutineExecutorBase b, PokeTradeDetail<T> detail, PokeTradeHub<T> hub) where T : PKM, new()
    {
        if (!CreateAssets)
            return;

        try
        {
            if (CreateTradeStart)
                GenerateBotConnection(b, detail);
            if (CreateWaitedTime)
                GenerateWaitedTime(detail.Time);
            if (CreateEstimatedTime)
                GenerateEstimatedTime(hub);
            if (CreateUsersInQueue)
                GenerateUsersInQueue(hub.Queues.Info.Count);
            if (CreateOnDeck)
                GenerateOnDeck(hub);
            if (CreateOnDeck2)
                GenerateOnDeck2(hub);
            if (CreateUserList)
                GenerateUserList(hub);
            if (CreateCompletedTrades)
                GenerateCompletedTrades(hub);
            if (CreateTradeStartSprite)
                GenerateBotSprite(b, detail);
        }
        catch (Exception e)
        {
            LogUtil.LogError(e.Message, nameof(StreamSettings));
        }
    }

    public override string ToString() => global::SysBot.Pokemon.Localization.AppLocalization.Get(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDeTransmisi_92B7DD3BA7);

    private static void GenerateBotSprite<T>(PokeRoutineExecutorBase b, PokeTradeDetail<T> detail) where T : PKM, new()
    {
        var func = CreateSpriteFile;
        if (func == null)
            return;
        var file = b.Connection.Name;
        var pk = detail.TradeData;
        func.Invoke(pk, $"sprite_{file}.png");
    }

    private void GenerateBotConnection<T>(PokeRoutineExecutorBase b, PokeTradeDetail<T> detail) where T : PKM, new()
    {
        var file = b.Connection.Name;
        var name = string.Format(TrainerTradeStart, detail.ID, detail.Trainer.TrainerName, (Species)detail.TradeData.Species);
        File.WriteAllText($"{file}.txt", L(name));
    }

    private void GenerateCompletedTrades<T>(PokeTradeHub<T> hub) where T : PKM, new()
    {
        var msg = string.Format(CompletedTradesFormat, hub.Config.Trade.CountStatsSettings.CompletedTrades);
        File.WriteAllText("completed.txt", L(msg));
    }

    private void GenerateEstimatedTime<T>(PokeTradeHub<T> hub) where T : PKM, new()
    {
        var count = hub.Queues.Info.Count;
        var estimate = hub.Config.Queues.EstimateDelay(count, hub.Bots.Count);

        // Minutes
        var wait = string.Format(EstimatedTimeFormat, estimate);
        File.WriteAllText("estimatedTime.txt", L(wait));

        // Expected to be fulfilled at this time
        var now = DateTime.Now;
        var difference = now.AddMinutes(estimate);
        var date = difference.ToString(EstimatedFulfillmentFormat);
        File.WriteAllText("estimatedTimestamp.txt", date);
    }

    private void GenerateOnDeck<T>(PokeTradeHub<T> hub) where T : PKM, new()
    {
        var ondeck = hub.Queues.Info.GetUserList(OnDeckFormat);
        ondeck = ondeck.Skip(OnDeckSkip).Take(OnDeckTake); // filter down
        File.WriteAllText("ondeck.txt", string.Join(OnDeckSeparator, ondeck));
    }

    private void GenerateOnDeck2<T>(PokeTradeHub<T> hub) where T : PKM, new()
    {
        var ondeck = hub.Queues.Info.GetUserList(OnDeckFormat2);
        ondeck = ondeck.Skip(OnDeckSkip2).Take(OnDeckTake2); // filter down
        File.WriteAllText("ondeck2.txt", string.Join(OnDeckSeparator2, ondeck));
    }

    private void GenerateUserList<T>(PokeTradeHub<T> hub) where T : PKM, new()
    {
        var users = hub.Queues.Info.GetUserList(UserListFormat);
        users = users.Skip(UserListSkip);
        if (UserListTake > 0)
            users = users.Take(UserListTake); // filter down
        File.WriteAllText("users.txt", string.Join(UserListSeparator, users));
    }

    private void GenerateUsersInQueue(int count)
    {
        var value = string.Format(UsersInQueueFormat, count);
        File.WriteAllText("queuecount.txt", L(value));
    }

    private void GenerateWaitedTime(DateTime time)
    {
        var now = DateTime.Now;
        var difference = now - time;
        var value = difference.ToString(WaitedTimeFormat);
        File.WriteAllText("waited.txt", value);
    }

    private string GetBlockFileName(PokeRoutineExecutorBase b) => string.Format(TradeBlockFormat, b.Connection.Name);

    private static string L(string message) => AppLocalization.LocalizeRuntimeMessage(message);
}
