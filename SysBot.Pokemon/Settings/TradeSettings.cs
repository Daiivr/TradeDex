using Discord;
using PKHeX.Core;
using SysBot.Base;
using SysBot.Pokemon.Localization;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.Json.Serialization;
using System.Threading;

namespace SysBot.Pokemon;

public class TradeSettings : IBotStateSettings, ICountSettings
{
    private const string CountStats = nameof(CountStats);

    private const string HOMELegality = nameof(HOMELegality);

    private const string TradeConfig = nameof(TradeConfig);

    private const string VGCPastesConfig = nameof(VGCPastesConfig);

    private const string Miscellaneous = nameof(Miscellaneous);

    private const string EmbedSettings = nameof(EmbedSettings);

    public override string ToString() => "Ajustes de configuración de Trade";

    [TypeConverter(typeof(ExpandableObjectConverter))]
    public class EmojiInfo
    {
        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LaCadenaCompletaParaEl_01E1756AB0)]
        public string EmojiString { get; set; } = string.Empty;

        public override string ToString()
        {
            return string.IsNullOrEmpty(EmojiString) ? "No establecido" : EmojiString;
        }
    }

    [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AjustesRelacionadosConLaConfiguraci_481D05912E), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDelTrade_B0A2A34881), Browsable(true)]
    public TradeSettingsCategory TradeConfiguration { get; set; } = new();

    [Category(VGCPastesConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AjustesRelacionadosConLaConfiguraci_22CA83EE74), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDeVgcpastes_0F48C060BF), Browsable(true)]
    public VGCPastesCategory VGCPastesConfiguration { get; set; } = new();

    [Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AjustesRelacionadosConElTrade_17C1AB46D3), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDelEmbedTrade_6BAFF7FDC8), Browsable(true)]
    public TradeEmbedSettingsCategory TradeEmbedSettings { get; set; } = new();

    [Category(CountStats), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AjustesRelacionadosConLasEstad_17D2F10EB1), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDeLasEstadSticas_7BBA567B62), Browsable(true)]
    public CountStatsSettingsCategory CountStatsSettings { get; set; } = new();

    [Category(TradeConfig), TypeConverter(typeof(CategoryConverter<TradeSettingsCategory>))]
    public class TradeSettingsCategory
    {
        public override string ToString() => "Ajustes de configuración de trade";

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DigoDeEnlaceNimo_852447887A), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.DigoNimoDeEnlaceComercial_185166CF58)]
        public int MinTradeCode { get; set; } = 0;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DigoDeEnlaceXimo_04F18A291F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.DigoDeEnlaceComercialXimo_B81CAEEB10)]
        public int MaxTradeCode { get; set; } = 9999_9999;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SiSeEstableceEnTrue_96A397B20D), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.AlmacenarReutilizarDigosDeTradeo_F0B15C00B1)]
        public bool StoreTradeCodes { get; set; } = true;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoEsperarPorUnUsuario_2523340194), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoEsperarPorUnUsuario_5C5B0333AD)]
        public int TradeWaitTime { get; set; } = 55;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CantidadXimaDeTiempoEn_CCBE2EB96B), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoXimoDeConfirmaciDe_661537AFB8)]
        public int MaxTradeConfirmTime { get; set; } = 45;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SeleccioneLaEspeciePorDefecto_54B05153AD), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EspeciesPorDefectoParaEl_0E086127EE)]
        public Species ItemTradeSpecies { get; set; } = Species.None;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ItemPorDefectoQueSe_9A54957F60), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ItemPorDefectoParaTrades_7C180D0BB0)]
        public HeldItem DefaultHeldItem { get; set; } = HeldItem.None;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SiSeEstableceEnTrue_211C4A3C62), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.SugerirMovimientosReaprendiblesPorDefecto_345C242E46)]
        public bool SuggestRelearnMoves { get; set; } = true;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ActivarDesactivarLosTradesPor_64026D4EBB), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.PermitirTradesPorLotes_8DA120A00D)]
        public bool AllowBatchTrades { get; set; } = true;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.VerificaElApodoElOt_E0D7D04B7B), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.HabilitarVerificaciDeSpam_4CF7CD3AA4)]
        public bool EnableSpamCheck { get; set; } = true;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.XimoDePokemonsDeUn_ED035D958E), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.XimoDePokMonPor_C05FA2D9EA)]
        public int MaxPkmsPerTrade { get; set; } = 6;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DumpTradeLaRutinaDe_8BFD203B11), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.DumpsXimosPorOperaci_D49DD951EA)]
        public int MaxDumpsPerTrade { get; set; } = 25;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DumpTradeLaRutinaDe_1FD8FA0B35), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.TiempoXimoDeDumpSegundos_438F238678)]
        public int MaxDumpTradeTime { get; set; } = 60;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DumpTradeSiEstActivada_3AEA98FA33), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.VerificaciDeLaLegalidadDel_CF2F5142A6)]
        public bool DumpTradeLegalityCheck { get; set; } = true;

        [Category(TradeConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CuandoEstaHabilitadoElBot_ACDB9E490F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.NoPermitirOfertasQueEvolucionan_8F7B800DEB)]
        public bool DisallowTradeEvolve { get; set; } = true;

        [Category(TradeConfig), Description("Ajustes LGPE.")]
        public int TradeAnimationMaxDelaySeconds = 25;

        public enum HeldItem
        {
            None = 0,

            MasterBall = 1,

            RareCandy = 50,

            ppUp = 51,

            ppMax = 53,

            BigPearl = 89,

            Nugget = 92,

            AbilityCapsule = 645,

            BottleCap = 795,

            GoldBottleCap = 796,

            expCandyL = 1127,

            expCandyXL = 1128,

            AbilityPatch = 1606,

            FreshStartMochi = 2479,
        }
    }

    [Category(EmbedSettings), TypeConverter(typeof(CategoryConverter<TradeEmbedSettingsCategory>))]
    public class TradeEmbedSettingsCategory
    {
        public override string ToString() => "Ajustes de configuración de Trade Embed";

        private bool _useEmbeds = true;

        [Category("General"), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AjustesPrincipalesDelEmbedDe_EFFB79BA66), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.General_0F21E8B9D6)]
        [JsonIgnore]
        public EmbedGeneralSettings General => new(this);

        [Category("Emojis"), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.AjustesDeEmojisUsadosPor_4F5E6AE170), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Emojis_FA70A5D7D8)]
        [JsonIgnore]
        public EmbedEmojiSettings Emojis => new(this);

        [Category("Contenido"), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.CamposQueSeMuestranDentro_7B9B658A87), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ContenidoMostrado_04BE5A7D04)]
        [JsonIgnore]
        public EmbedContentSettings Content => new(this);

        public sealed class EmbedGeneralSettings(TradeEmbedSettingsCategory settings)
        {
            public override string ToString() => "Ajustes generales del embed";

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SiEsVerdaderoMostrarHermosos_27CBAFA925), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.UsarEmbeds_79F89F7BBF)]
            public bool UseEmbeds
            {
                get => settings.UseEmbeds;
                set => settings.UseEmbeds = value;
            }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TamaPreferidoDeLaImagen_3311FA2185), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.TamaDeLaImagenDel_3ABADCCCFD)]
            public ImageSize PreferredImageSize
            {
                get => settings.PreferredImageSize;
                set => settings.PreferredImageSize = value;
            }

            [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.OpcionesExtrasParaElEmbed_1D0213DF3F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.OpcionesExtras_95508E5342)]
            public EmbedTxTOptions ExtraEmbedOptions
            {
                get => settings.ExtraEmbedOptions;
                set => settings.ExtraEmbedOptions = value ?? new();
            }
        }

        public sealed class EmbedEmojiSettings(TradeEmbedSettingsCategory settings)
        {
            public override string ToString() => "Ajustes de emojis del embed";

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarLosIconosDeTipo_1DA6E865BE), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarEmojisDeMovimientos_081240BC25)]
            public bool MoveTypeEmojis
            {
                get => settings.MoveTypeEmojis;
                set => settings.MoveTypeEmojis = value;
            }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarLosIconosDeTera_42ADB999D2), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarEmojisDeTipoTera_A9A391E240)]
            public bool UseTeraEmojis
            {
                get => settings.UseTeraEmojis;
                set => settings.UseTeraEmojis = value;
            }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SiEsVerdaderoSeMostrar_FDEF2CA3BE), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.UsarEmojisDeTama_72F193DB13)]
            public bool UseScaleEmojis
            {
                get => settings.UseScaleEmojis;
                set => settings.UseScaleEmojis = value;
            }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.InformaciPersonalizadaDeEmojiPara_33B90764A8), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisDeMovimientos_98568F4974)]
            public List<MoveTypeEmojiInfo> CustomTypeEmojis
            {
                get => settings.CustomTypeEmojis;
                set => settings.CustomTypeEmojis = value ?? [];
            }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDeEmojisParaTodos_E5EFF0E1F8), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisDeTipoTera_4289D59E1A)]
            public List<TeraTypeEmojiInfo> TeraTypeEmojis
            {
                get => settings.TeraTypeEmojis;
                set => settings.TeraTypeEmojis = value ?? [];
            }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.InformacionDelEmojiParaMostrar_317736C8DD), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiDeMovimientoPlus_32A1CD2076)]
            public EmojiInfo UsePlusMoveEmoji
            {
                get => settings.UsePlusMoveEmoji;
                set => settings.UsePlusMoveEmoji = value ?? new();
            }

            [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDeEmojisParaLas_44065A374F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisDeTama_E219E13552)]
            public ScaleEmojisSettings ScaleEmojis
            {
                get => settings.ScaleEmojis;
                set => settings.ScaleEmojis = value ?? new();
            }

            [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDeEmojisParaPok_8BF09BB995), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisShiny_0A871C21B5)]
            public ShinyEmojisSettings ShinyEmojis
            {
                get => settings.ShinyEmojis;
                set => settings.ShinyEmojis = value ?? new();
            }

            [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDeEmojisParaNeros_F6E806439C), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisDeNero_0A55C96B83)]
            public GenderEmojisSettings GenderEmojis
            {
                get => settings.GenderEmojis;
                set => settings.GenderEmojis = value ?? new();
            }

            [TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDeEmojisParaMarcas_FFC6FAC34F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisDeMarcasEstadosEspeciales_8C6AA84159)]
            public SpecialMarksEmojisSettings SpecialMarksEmojis
            {
                get => settings.SpecialMarksEmojis;
                set => settings.SpecialMarksEmojis = value ?? new();
            }
        }

        public sealed class EmbedContentSettings(TradeEmbedSettingsCategory settings)
        {
            public override string ToString() => "Campos visibles del embed";

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SeMostrarLaEscalaEn_41CBF3B2B4), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarTama_84814752BE)]
            public bool ShowScale { get => settings.ShowScale; set => settings.ShowScale = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarElTeraTipoEn_168D02DA46), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarTeraTipo_A75E16C15C)]
            public bool ShowTeraType { get => settings.ShowTeraType; set => settings.ShowTeraType = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SeMostrarElNivelEn_EE6CA74F6F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarNivel_73825D6ACA)]
            public bool ShowLevel { get => settings.ShowLevel; set => settings.ShowLevel = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostraraLaBallEnEl_D09A390E1B), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarBall_24C1FCFF97)]
            public bool ShowBall { get => settings.ShowBall; set => settings.ShowBall = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostraraElNivelDeEncuentro_A931007F99), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarNivelDeEncuentro_9A8CCBC88B)]
            public bool ShowMetLevel { get => settings.ShowMetLevel; set => settings.ShowMetLevel = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarMetdateEnElEmbed_8285B395EF), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarFechaDeEncuentro_31502442F2)]
            public bool ShowMetDate { get => settings.ShowMetDate; set => settings.ShowMetDate = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostraraLaUbicacionDeEncuentro_5E935EF6C4), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarUbicacionDeEncuentro_65390FD062)]
            public bool ShowMetLocation { get => settings.ShowMetLocation; set => settings.ShowMetLocation = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SeMostrarHabilidadEnEl_7572A5196C), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarHabilidad_B7A818BB76)]
            public bool ShowAbility { get => settings.ShowAbility; set => settings.ShowAbility = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SeMostrarLaNaturalezaEn_B8BA3ACBB4), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarNaturaleza_014237FCF2)]
            public bool ShowNature { get => settings.ShowNature; set => settings.ShowNature = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarElIdiomaEnEl_6772304245), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarIdioma_D28BD83530)]
            public bool ShowLanguage { get => settings.ShowLanguage; set => settings.ShowLanguage = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarIvsEnElEmbed_AF454C44F4), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarIvs_63D561CA74)]
            public bool ShowIVs { get => settings.ShowIVs; set => settings.ShowIVs = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarLosEvsEnEl_9CB6F367E8), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarEvs_3FE89EECE3)]
            public bool ShowEVs { get => settings.ShowEVs; set => settings.ShowEVs = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarGvsEnElEmbed_C2EEDA18A4), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarGvsParaPla_BBFB57772B)]
            public bool ShowGVs { get => settings.ShowGVs; set => settings.ShowGVs = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarAvsEnElEmbed_6C0D02F335), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarAvsParaLgpe_6EA79104A3)]
            public bool ShowAVs { get => settings.ShowAVs; set => settings.ShowAVs = value; }

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarElRastreadorHomeEn_A972F7F9F8), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarRastreador_812E1F2F40)]
            public bool ShowTracker { get => settings.ShowTracker; set => settings.ShowTracker = value; }
        }

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SiEsVerdaderoMostrarHermosos_27CBAFA925), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.UsarEmbeds_79F89F7BBF)]
        public bool UseEmbeds
        {
            get => _useEmbeds;
            set
            {
                _useEmbeds = value;
                OnUseEmbedsChanged();
            }
        }

        private void OnUseEmbedsChanged()
        {
            if (!_useEmbeds)
            {
                PreferredImageSize = ImageSize.Size128x128;
                MoveTypeEmojis = false;
                ShowScale = false;
                ShowTeraType = false;
                ShowLevel = false;
                ShowBall = false;
                ShowMetLevel = false;
                ShowMetDate = false;
                ShowMetLocation = false;
                ShowAbility = false;
                ShowNature = false;
                ShowIVs = false;
            }
        }

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TamaPreferidoDeLaImagen_3311FA2185), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.TamaDeLaImagenDel_3ABADCCCFD)]
        public ImageSize PreferredImageSize { get; set; } = ImageSize.Size128x128;

        [Browsable(false), Category(EmbedSettings), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.OpcionesExtrasParaElEmbed_1D0213DF3F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.OpcionesExtras_95508E5342)]
        public EmbedTxTOptions ExtraEmbedOptions { get; set; } = new();

        public class EmbedTxTOptions
        {
            private const string LegacySpanishNonNativeText = "*Puede que no pueda ir a HOME y AutoOT no fue aplicado.*";
            private const string PreviousEnglishNonNativeText = "*Cannot enter HOME & AutoOT not applied.*";
            private const string PreviousSpanishNonNativeText = "*No puede entrar a HOME y AutoOT no fue aplicado.*";
            private const string DefaultEnglishNonNativeText = "*It may not be able to enter HOME and AutoOT was not applied.*";

            private string _nonNativeTexT = string.Empty;

            public override string ToString() => "(Collection)";

            [Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.UrlQueApareceAlHacer_AABD1BE8BE), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.UrlDelTuloDelEmbed_3A8D7501BC)]
            public string TradingBotUrl { get; set; } = string.Empty;

            [Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MensajeQueApareceEnEl_713924CCEC), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.TextoParaPokMonNo_F85BD07361)]
            public string NonNativeTexT
            {
                get => IsDefaultNonNativeText(_nonNativeTexT)
                    ? AppLocalization.Get(LocalizationKeys.DiscordCannotEnterHomeAutoOt)
                    : _nonNativeTexT;
                set => _nonNativeTexT = IsDefaultNonNativeText(value) ? string.Empty : value;
            }

            private static bool IsDefaultNonNativeText(string? value)
            {
                if (string.IsNullOrWhiteSpace(value))
                    return true;

                var trimmed = value.Trim();
                return trimmed.Equals(LegacySpanishNonNativeText, StringComparison.Ordinal) ||
                       trimmed.Equals(PreviousEnglishNonNativeText, StringComparison.Ordinal) ||
                       trimmed.Equals(PreviousSpanishNonNativeText, StringComparison.Ordinal) ||
                       trimmed.Equals(DefaultEnglishNonNativeText, StringComparison.Ordinal);
            }
        }

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarLosIconosDeTipo_1DA6E865BE), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarEmojisDeMovimientos_081240BC25)]
        public bool MoveTypeEmojis { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarLosIconosDeTera_403192A23E), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarEmojisDeTipoTera_A9A391E240)]
        public bool UseTeraEmojis { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SiEsVerdaderoSeMostrar_FDEF2CA3BE), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.UsarEmojisDeTama_72F193DB13)]
        public bool UseScaleEmojis { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.InformaciPersonalizadaDeEmojiPara_33B90764A8), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisDeMovimientos_98568F4974)]
        public List<MoveTypeEmojiInfo> CustomTypeEmojis { get; set; } =
        [
            new(MoveType.Bug),
            new(MoveType.Fire),
            new(MoveType.Flying),
            new(MoveType.Ground),
            new(MoveType.Water),
            new(MoveType.Grass),
            new(MoveType.Ice),
            new(MoveType.Rock),
            new(MoveType.Ghost),
            new(MoveType.Steel),
            new(MoveType.Fighting),
            new(MoveType.Electric),
            new(MoveType.Dragon),
            new(MoveType.Psychic),
            new(MoveType.Dark),
            new(MoveType.Normal),
            new(MoveType.Poison),
            new(MoveType.Fairy),
            new(MoveType.Stellar)
        ];

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDeEmojisParaTodos_E5EFF0E1F8), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisDeTipoTera_4289D59E1A)]
        public List<TeraTypeEmojiInfo> TeraTypeEmojis { get; set; } =
        [
            new(MoveType.Bug),
            new(MoveType.Fire),
            new(MoveType.Flying),
            new(MoveType.Ground),
            new(MoveType.Water),
            new(MoveType.Grass),
            new(MoveType.Ice),
            new(MoveType.Rock),
            new(MoveType.Ghost),
            new(MoveType.Steel),
            new(MoveType.Fighting),
            new(MoveType.Electric),
            new(MoveType.Dragon),
            new(MoveType.Psychic),
            new(MoveType.Dark),
            new(MoveType.Normal),
            new(MoveType.Poison),
            new(MoveType.Fairy),
            new(MoveType.Stellar)
        ];

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.InformacionDelEmojiParaMostrar_317736C8DD), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiDeMovimientoPlus_32A1CD2076)]
        public EmojiInfo UsePlusMoveEmoji { get; set; } = new EmojiInfo();

        [Browsable(false), Category(EmbedSettings), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDeEmojisParaLas_44065A374F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisDeTama_E219E13552)]
        public ScaleEmojisSettings ScaleEmojis { get; set; } = new();

        public class ScaleEmojisSettings
        {
            public override string ToString() => "(Collection)";

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiParaLaEscalaXxxs_0AC655602C), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiEscalaXxxs_853E1EB849)]
            public EmojiInfo ScaleXXXSEmoji { get; set; } = new();

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiParaLaEscalaXxxl_924B727CE5), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiEscalaXxxl_D8C4090A9A)]
            public EmojiInfo ScaleXXXLEmoji { get; set; } = new();
        }

        [Browsable(false), Category(EmbedSettings), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDeEmojisParaPok_8BF09BB995), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisShiny_0A871C21B5)]
        public ShinyEmojisSettings ShinyEmojis { get; set; } = new();

        public class ShinyEmojisSettings
        {
            public override string ToString() => "(Collection)";

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiParaPokMonCon_8F32631ED9), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiShinySquare_B6C589B832)]
            public EmojiInfo ShinySquareEmoji { get; set; } = new();

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiParaPokMonShiny_5436AFF74C), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiShinyNormal_D0E1499173)]
            public EmojiInfo ShinyNormalEmoji { get; set; } = new();
        }

        [Browsable(false), Category(EmbedSettings), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDeEmojisParaNeros_F6E806439C), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisDeNero_0A55C96B83)]
        public GenderEmojisSettings GenderEmojis { get; set; } = new();

        public class GenderEmojisSettings
        {
            public override string ToString() => "(Collection)";

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LaCadenaCompletaParaEl_2719C34AD3), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiMasculino_812819EF21)]
            public EmojiInfo MaleEmoji { get; set; } = new();

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LaCadenaCompletaParaEl_69773FDF90), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiFemenino_54FF824F0F)]
            public EmojiInfo FemaleEmoji { get; set; } = new();
        }

        [Browsable(false), Category(EmbedSettings), TypeConverter(typeof(ExpandableObjectConverter)), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ConfiguraciDeEmojisParaMarcas_FFC6FAC34F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojisDeMarcasEstadosEspeciales_8C6AA84159)]
        public SpecialMarksEmojisSettings SpecialMarksEmojis { get; set; } = new();

        public class SpecialMarksEmojisSettings
        {
            public override string ToString() => "(Collection)";

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiUtilizadoParaRepresentarEl_426CA06A01), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiDeRegaloMisterioso_B3A4D673F1)]
            public EmojiInfo MysteryGiftEmoji { get; set; } = new();

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiUtilizadoParaRepresentarLa_948176A8A9), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiDeLaMarcaAlfa_C18A9DEBB4)]
            public EmojiInfo AlphaMarkEmoji { get; set; } = new();

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiUtilizadoParaRepresentarLa_E758ABF9EF), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiDeLaMarcaImbatible_95A11B2947)]
            public EmojiInfo MightiestMarkEmoji { get; set; } = new();

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiUtilizadoParaRepresentarPok_584742BFDF), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiDeAlfaPla_4C0986D177)]
            public EmojiInfo AlphaPLAEmoji { get; set; } = new();

            [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiUtilizadoParaRepresentarPok_0363EF897F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmojiDeGigantamax_D9D2D256C6)]
            public EmojiInfo GigantamaxEmoji { get; set; } = new();
        }

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SeMostrarLaEscalaEn_41CBF3B2B4), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarTama_84814752BE)]
        public bool ShowScale { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarElTeraTipoEn_168D02DA46), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarTeraTipo_A75E16C15C)]
        public bool ShowTeraType { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SeMostrarElNivelEn_EE6CA74F6F), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarNivel_73825D6ACA)]
        public bool ShowLevel { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostraraLaBallEnEl_D09A390E1B), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarBall_24C1FCFF97)]
        public bool ShowBall { get; set; } = false;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostraraElNivelDeEncuentro_A931007F99), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarNivelDeEncuentro_9A8CCBC88B)]
        public bool ShowMetLevel { get; set; } = false;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarMetdateEnElEmbed_8285B395EF), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarFechaDeEncuentro_31502442F2)]
        public bool ShowMetDate { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostraraLaUbicacionDeEncuentro_5E935EF6C4), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarUbicacionDeEncuentro_65390FD062)]
        public bool ShowMetLocation { get; set; } = false;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SeMostrarHabilidadEnEl_7572A5196C), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarHabilidad_B7A818BB76)]
        public bool ShowAbility { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.SeMostrarLaNaturalezaEn_B8BA3ACBB4), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarNaturaleza_014237FCF2)]
        public bool ShowNature { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarElIdiomaEnEl_6772304245), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarIdioma_D28BD83530)]
        public bool ShowLanguage { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarIvsEnElEmbed_AF454C44F4), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarIvs_63D561CA74)]
        public bool ShowIVs { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarLosEvsEnEl_9CB6F367E8), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarEvs_3FE89EECE3)]
        public bool ShowEVs { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarGvsEnElEmbed_C2EEDA18A4), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarGvsParaPla_BBFB57772B)]
        public bool ShowGVs { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarAvsEnElEmbed_6C0D02F335), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarAvsParaLgpe_6EA79104A3)]
        public bool ShowAVs { get; set; } = true;

        [Browsable(false), Category(EmbedSettings), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarElRastreadorHomeEn_A972F7F9F8), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.MostrarRastreador_812E1F2F40)]
        public bool ShowTracker { get; set; } = true;
    }

    [Category(VGCPastesConfig), TypeConverter(typeof(CategoryConverter<VGCPastesCategory>))]
    public class VGCPastesCategory
    {
        public override string ToString() => "Ajustes de configuración de VGCPastes";

        [Category(VGCPastesConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.PermitirLosUsuariosSolicitarGenerar_89EA032DAC), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.PermitirSolicitudesVgcpaste_BD02A80D91)]
        public bool AllowRequests { get; set; } = true;

        [Category(VGCPastesConfig), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.GidDeLaPestaDe_E32BCEB896), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.GidDeLaHojaDe_A76A66C256)]
        public int GID { get; set; } = 1837599752;
    }

    [Category(Miscellaneous), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ApagaLaPantallaDeLa_88FEB23817), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.ApagarPantalla_01A2EB7F27)]
    public bool ScreenOff { get; set; } = false;

    /// <summary>
    /// Gets a random trade code based on the range settings.
    /// </summary>
    public int GetRandomTradeCode() => Util.Rand.Next(TradeConfiguration.MinTradeCode, TradeConfiguration.MaxTradeCode + 1);

    public static List<Pictocodes> GetRandomLGTradeCode(bool randomtrade = false)
    {
        var lgcode = new List<Pictocodes>();
        if (randomtrade)
        {
            for (int i = 0; i <= 2; i++)
            {
                // code.Add((pictocodes)Util.Rand.Next(10));
                lgcode.Add(Pictocodes.Pikachu);
            }
        }
        else
        {
            for (int i = 0; i <= 2; i++)
            {
                lgcode.Add((Pictocodes)Util.Rand.Next(10));

                // code.Add(pictocodes.Pikachu);
            }
        }
        return lgcode;
    }

    [Category(CountStats), TypeConverter(typeof(CategoryConverter<CountStatsSettingsCategory>))]
    public class CountStatsSettingsCategory
    {
        public override string ToString() => "Estadísticas del recuento de trades";

        private int _completedSurprise;

        private int _completedDistribution;

        private int _completedTrades;

        private int _completedSeedChecks;

        private int _completedClones;

        private int _completedDumps;

        private int _completedFixOTs;

        [Category(CountStats), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TradesSorpresasFinalizados_9F5C947D05)]
        public int CompletedSurprise
        {
            get => _completedSurprise;
            set => _completedSurprise = value;
        }

        [Category(), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TradesDeEnlacesFinalizadosDistribuci_E076A64ED1)]
        public int CompletedDistribution
        {
            get => _completedDistribution;
            set => _completedDistribution = value;
        }

        [Category(CountStats), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TradesDeEnlaceCompletadosUsuario_A79677C67E)]
        public int CompletedTrades
        {
            get => _completedTrades;
            set => _completedTrades = value;
        }

        [Category(CountStats), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TradesFixotCompletadosUsuarioEspec_2DC8739C8F)]
        public int CompletedFixOTs
        {
            get => _completedFixOTs;
            set => _completedFixOTs = value;
        }

        [Browsable(false)]
        [Category(CountStats), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TradesDeControlDeSemillas_1564EF90AE)]
        public int CompletedSeedChecks
        {
            get => _completedSeedChecks;
            set => _completedSeedChecks = value;
        }

        [Category(CountStats), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TradesDeClonacionCompletadosUsuario_41AB4B430C)]
        public int CompletedClones
        {
            get => _completedClones;
            set => _completedClones = value;
        }

        [Category(CountStats), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.TradesDeDumpsFinalizadosUsuario_1F1EADB8A8)]
        public int CompletedDumps
        {
            get => _completedDumps;
            set => _completedDumps = value;
        }

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ControlaSiLosRecuentosDe_C9EBEC926D), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmitirRecuentosAlComprobarEstado_936EEFB879)]
        public bool EmitCountsOnStatusCheck { get; set; }

        public void AddCompletedTrade() => Interlocked.Increment(ref _completedTrades);

        public void AddCompletedSeedCheck() => Interlocked.Increment(ref _completedSeedChecks);

        public void AddCompletedSurprise() => Interlocked.Increment(ref _completedSurprise);

        public void AddCompletedDistribution() => Interlocked.Increment(ref _completedDistribution);

        public void AddCompletedDumps() => Interlocked.Increment(ref _completedDumps);

        public void AddCompletedClones() => Interlocked.Increment(ref _completedClones);

        public void AddCompletedFixOTs() => Interlocked.Increment(ref _completedFixOTs);

        public IEnumerable<string> GetNonZeroCounts()
        {
            if (!EmitCountsOnStatusCheck)
                yield break;
            if (CompletedSeedChecks != 0)
                yield return $"Seed Check Trades: {CompletedSeedChecks}";
            if (CompletedClones != 0)
                yield return $"Clone Trades: {CompletedClones}";
            if (CompletedDumps != 0)
                yield return $"Dump Trades: {CompletedDumps}";
            if (CompletedTrades != 0)
                yield return $"Link Trades: {CompletedTrades}";
            if (CompletedDistribution != 0)
                yield return $"Distribution Trades: {CompletedDistribution}";
            if (CompletedFixOTs != 0)
                yield return $"FixOT Trades: {CompletedFixOTs}";
            if (CompletedSurprise != 0)
                yield return $"Surprise Trades: {CompletedSurprise}";
        }
    }

    [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ControlaSiLosRecuentosDe_C9EBEC926D), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.EmitirRecuentosAlComprobarEstado_936EEFB879)]
    public bool EmitCountsOnStatusCheck
    {
        get => CountStatsSettings.EmitCountsOnStatusCheck;
        set => CountStatsSettings.EmitCountsOnStatusCheck = value;
    }

    public IEnumerable<string> GetNonZeroCounts()
    {
        // Delegating the call to CountStatsSettingsCategory
        return CountStatsSettings.GetNonZeroCounts();
    }

    public class CategoryConverter<T> : TypeConverter
    {
        public override bool GetPropertiesSupported(ITypeDescriptorContext? context) => true;

        public override PropertyDescriptorCollection GetProperties(ITypeDescriptorContext? context, object value, Attribute[]? attributes)
        {
            var properties = TypeDescriptor.GetProperties(typeof(T), attributes ?? []);
            var browsable = properties.Cast<PropertyDescriptor>().Where(p => p.IsBrowsable).ToArray();
            return new PropertyDescriptorCollection(browsable, true);
        }

        public override bool CanConvertTo(ITypeDescriptorContext? context, Type? destinationType) => destinationType != typeof(string) && base.CanConvertTo(context, destinationType);
    }

    public enum ImageSize
    {
        Size256x256,

        Size128x128
    }

    public enum MoveType
    {
        Normal,
        Fighting,
        Flying,
        Poison,
        Ground,
        Rock,
        Bug,
        Ghost,
        Steel,
        Fire,
        Water,
        Grass,
        Electric,
        Psychic,
        Ice,
        Dragon,
        Dark,
        Fairy,
        Stellar
    }

    public class MoveTypeEmojiInfo
    {
        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ElTipoTera_1AF4FA1175)]
        public MoveType MoveType { get; set; }
        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LaCadenaDeEmojisDe_31DAF3BAFB)]
        public string EmojiCode { get; set; } = string.Empty;
        public MoveTypeEmojiInfo()
        { }
        public MoveTypeEmojiInfo(MoveType moveType)
        {
            MoveType = moveType;
            EmojiCode = string.Empty;
        }
        public override string ToString()
        {
            if (string.IsNullOrEmpty(EmojiCode))
                return MoveType.ToString();
            return $"{EmojiCode}";
        }
    }

    public class TeraTypeEmojiInfo
    {
        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.ElTipoTera_1AF4FA1175)]
        public MoveType MoveType { get; set; }
        [global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.LaCadenaDeEmojisDe_31DAF3BAFB)]
        public string EmojiCode { get; set; }
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
        public TeraTypeEmojiInfo()
        { }
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
        public TeraTypeEmojiInfo(MoveType teraType)
#pragma warning restore CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider declaring as nullable.
        {
            MoveType = teraType;
        }
        public override string ToString()
        {
            if (string.IsNullOrEmpty(EmojiCode))
                return MoveType.ToString();
            return $"{EmojiCode}";
        }
    }
}
