using System;
using System.ComponentModel;
using System.Linq;
using SysBot.Pokemon.Localization;

namespace SysBot.Pokemon
{
    public class BilibiliSettings
    {
        private const string Startup = nameof(Startup);

        public override string ToString() => "Configuracion de integracion de Bilibili";

        // Startup

        [Category(Startup), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.DirectorioDeLogsDeBilibili_1C865DAE0E)]
        public string LogUrl { get; set; } = string.Empty;

        [Category(Startup), global::SysBot.Pokemon.Localization.ResourceDescription(global::SysBot.Pokemon.Localization.UserMessageKeys.IdDeLaSalaDe_E58F1BD2F2)]
        public int RoomId { get; set; } = 0;
    }
}
