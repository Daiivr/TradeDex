using PKHeX.Core;
using PKHeX.Core.AutoMod;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;

namespace SysBot.Pokemon;

public class LegalitySettings
{
    private const string Generate = nameof(Generate);

    private const string Misc = nameof(Misc);

    private string DefaultTrainerName = "FreeMons.Org";

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PermitaQueLosUsuariosEnv_B0F5261292)]
    public bool AllowBatchCommands { get; set; } = true;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PermitaLosUsuariosEnviarOt_320562EC3E), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.PermitirSobrescribirLosDatosDel_E12BC947E4)]
    public bool AllowTrainerDataOverride { get; set; } = true;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EvitaElIntercambioDePok_48BD6631F3), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.NoPermitirPokMonNo_940D795567)]
    public bool DisallowNonNatives { get; set; } = false;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ImpideIntercambiarPokMonQue_236256530C), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.NoPermitirPokMonsCon_EE0AEB8C72)]
    public bool DisallowTracked { get; set; } = false;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ElBotCrearUnPok_E8330C418A), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.HabilitarLosHuevosDePascua_3B59F3778B)]
    public bool EnableEasterEggs { get; set; } = false;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RequiereElRastreadorHomeAl_C30E1A5963), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.HabilitarLaComprobaciDelRastreador_729FE34744)]
    public bool EnableHOMETrackerCheck { get; set; } = false;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SuponeQueLosSetsDe_16A9369C5A)]
    public bool ForceLevel100for50 { get; set; } = false;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.FuerzaLaBolaEspecificadaSi_E7A7686BDA)]
    public bool ForceSpecifiedBall { get; set; } = true;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdiomaPredeterminadoParaArchivosPkm_4EE92E6B5B), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Idioma_7B4691B522)]
    public LanguageID GenerateLanguage { get; set; } = LanguageID.English;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.NombreDeEntrenadorOriginalPredeterminado_A221DC36E1), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Ot_29A6B7A9C4)]
    public string GenerateOT
    {
        get => DefaultTrainerName;
        set
        {
            if (!StringsUtil.IsSpammyString(value))
                DefaultTrainerName = value;
        }
    }

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CarpetaParaArchivosPkmCon_9329854898)]
    public string GeneratePathTrainerInfo { get; set; } = string.Empty;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdSecretoSidPredeterminadoDe_82E418B38F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Sid_BFC377E323)]
    public ushort GenerateSID16 { get; set; } = 54321;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdDeEntrenadorTidPredeterminado_DB8E8DD525), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Tid_56174A08D7)]
    public ushort GenerateTID16 { get; set; } = 12345;

    // Generate

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.RutaDelDirectorioMgdbPara_D64A6E250C), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.RutaDeLaCarpetaMgdb_4130EE916A)]
    public string MGDBPath { get; set; } = string.Empty;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ElOrdenEnElQue_416B70DABD)]
    public List<EncounterTypeGroup> PrioritizeEncounters { get; set; } =
[
    EncounterTypeGroup.Trade, EncounterTypeGroup.Slot,
        EncounterTypeGroup.Mystery, EncounterTypeGroup.Egg,
        EncounterTypeGroup.Static,
    ];
    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MethodOfSearchingForEncounters_C9449AA9F9)]
    public GameVersionPriorityType GameVersionPriority { get; set; } = GameVersionPriorityType.PriorityOrder;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SiPrioritizegameEstEstablecidoEn_3B425D0A25), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.PriorizarJuego_A2776D38C5)]
    public bool PrioritizeGame { get; set; } = false;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ElOrdenDeLasVersiones_781DE7DE11)]
    public List<GameVersion> PriorityOrder { get; set; } = Enum.GetValues<GameVersion>().Where(GameUtil.IsValidSavedVersion).Reverse().ToList();

    // Misc
    [Browsable(false)]
    [Category(Misc), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ElimineLosRastreadoresHomePara_5642FC677B)]
    public bool ResetHOMETracker { get; set; } = false;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EstableceTodasLasCintasLegales_5D975C8B5B), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EstablecerTodasLasCintasLegales_162C1C1F36)]
    public bool SetAllLegalRibbons { get; set; } = false;

    [Browsable(false)]
    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AgregaLaVersiDeBatalla_C33D81F3B4)]
    public bool SetBattleVersion { get; set; } = false;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EstableceUnaPokeballDelMismo_F54105F98C)]
    public bool SetMatchingBalls { get; set; } = true;

    [Category(Generate), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoXimoEnSegundosEmplear_2BC6ABC960), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoXimoDeEspera_D1BAE9AE1A)]
    public int Timeout { get; set; } = 20;

    [Category(Misc), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AplicarPokMonLidosCon_1262DFD82A), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.UtilizarLaInformaciDelEntrenador_4F4E41E30A)]
    public bool UseTradePartnerInfo { get; set; } = true;

    public override string ToString() => "Configuración de generación de legalidad";
}
