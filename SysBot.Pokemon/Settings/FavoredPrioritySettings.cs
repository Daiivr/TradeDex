using System;
using System.ComponentModel;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon;

public class FavoredPrioritySettings : IFavoredCPQSetting
{
    private const float _bmax = 3;

    private const float _bmin = 1;

    private const float _mexp = 0.5f;

    // We want to allow hosts to give preferential treatment, while still providing service to users without favor.
    // These are the minimum values that we permit. These values yield a fair placement for the favored.
    private const int _mfi = 2;

    private const float _mmul = 0.1f;

    private const string Configure = nameof(Configure);

    private const string Operation = nameof(Operation);

    private float _bypassFactor = 1.5f;

    private float _exponent = 0.777f;

    private int _minimumFreeAhead = _mfi;

    private float _multiply = 0.5f;

    [Category(Configure), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.InsertadoDespuDeUsuariosDesfavorecidos_06A9415B19), global::SysBot.Pokemon.Localization.ResourceDisplayName(global::SysBot.Pokemon.Localization.UserMessageKeys.Exponente_CA81C6F70D)]
    public float Exponent
    {
        get => _exponent;
        set => _exponent = Math.Max(_mexp, value);
    }

    [Category(Configure), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroDeUsuariosDesfavorecidosQue_7B359D3FE6)]
    public int MinimumFreeAhead
    {
        get => _minimumFreeAhead;
        set => _minimumFreeAhead = Math.Max(_mfi, value);
    }

    [Category(Configure), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MeroNimoDeUsuariosDesfavorecidos_51A2F3185E)]
    public int MinimumFreeBypass => (int)Math.Ceiling(MinimumFreeAhead * MinimumFreeBypassFactor);

    [Category(Configure), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.EscalarQueSeMultiplicaPor_A3D2019B5F)]
    public float MinimumFreeBypassFactor
    {
        get => _bypassFactor;
        set => _bypassFactor = Math.Min(_bmax, Math.Max(_bmin, value));
    }

    [Category(Operation), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DeterminaMoSeCalculaLa_CFEDE8BD94)]
    public FavoredMode Mode { get; set; }

    [Browsable(false)]
    public bool EnableFavoritism
    {
        get => Mode != FavoredMode.None;
        set => Mode = value ? FavoredMode.Multiply : FavoredMode.None;
    }

    [Browsable(false)]
    public int SkipPercentage
    {
        get => (int)Math.Round((1 - Multiply) * 100);
        set => Multiply = 1 - Math.Clamp(value, 0, 100) / 100f;
    }

    [Browsable(false)]
    public int MinimumRegularUsersFirst
    {
        get => MinimumFreeAhead;
        set => MinimumFreeAhead = value;
    }

    [Category(Configure), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.MultiplicarInsertadoDespuDeUsuarios_90EF8171FA)]
    public float Multiply
    {
        get => _multiply;
        set => _multiply = Math.Max(_mmul, value);
    }

    public override string ToString() => "Configuración de favoritismo";
}
