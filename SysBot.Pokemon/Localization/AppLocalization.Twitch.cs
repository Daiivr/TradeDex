using System.Collections.Generic;

namespace SysBot.Pokemon.Localization;

public static partial class AppLocalization
{
    private static void AddTwitchTranslations(Dictionary<string, string> target, AppLanguage language)
    {
        var es = language == AppLanguage.Spanish;
        target[TwitchLocalizationKeys.Connected] = es ? "Chat y susurros de Twitch conectados." : "Twitch chat and whispers connected.";
        target[TwitchLocalizationKeys.ConnectedChat] = es ? "¡Bot de Twitch conectado!" : "Twitch bot connected!";
        target[TwitchLocalizationKeys.MissingSettings] = es ? "Twitch requiere un nombre de usuario y un canal." : "Twitch is configured but requires a username and channel.";
        target[TwitchLocalizationKeys.ConnectionFailed] = es ? "Error de conexión de Twitch ({0})." : "Twitch connection failed ({0}).";
        target[TwitchLocalizationKeys.CommandFailed] = es ? "Error al procesar un comando de Twitch ({0})." : "Twitch command failed ({0}).";
        target[TwitchLocalizationKeys.RequestFailed] = es ? "No se pudo procesar tu solicitud. Inténtalo de nuevo." : "Unable to process your request. Please try again.";
        target[TwitchLocalizationKeys.InvalidCode] = es ? "Envía exactamente ocho dígitos por susurro (por ejemplo, 1234 5678)." : "Whisper exactly eight digits (for example, 1234 5678).";
        target[TwitchLocalizationKeys.LgpeUnsupported] = es ? "Los intercambios con código numérico de Twitch no están disponibles en Let's Go. Usa Discord o el Portal de Intercambios para los códigos de imágenes." : "Twitch numeric-code trades are not supported in Let's Go; use Discord or the Trade Portal for pictocode trades.";
        target[TwitchLocalizationKeys.LgpeInvalidCode] = es ? "Envía exactamente tres nombres de pictogramas de Let's Go por susurro (por ejemplo, Pikachu Eevee Bulbasaur). Válidos: Pikachu, Eevee, Bulbasaur, Charmander, Squirtle, Pidgey, Caterpie, Rattata, Jigglypuff y Diglett." : "Whisper exactly three Let's Go pictogram names (for example, Pikachu Eevee Bulbasaur). Valid names: Pikachu, Eevee, Bulbasaur, Charmander, Squirtle, Pidgey, Caterpie, Rattata, Jigglypuff and Diglett.";
        target[TwitchLocalizationKeys.LgpePendingAdded] = es ? "@{0}: Solicitud añadida a la lista de espera. Envíame los tres pictogramas de tu código de Let's Go por susurro en un máximo de dos minutos. Ejemplo: Pikachu Eevee Bulbasaur. ¡No lo publiques en el chat!" : "@{0}: Added to the waiting list. Whisper your three Let's Go trade pictograms within two minutes. Example: Pikachu Eevee Bulbasaur. Do not post them in chat!";
        target[TwitchLocalizationKeys.LgpeWhisperCode] = es ? "Envía los tres pictogramas de tu código de intercambio de Let's Go por susurro para completar tu solicitud." : "Whisper your three Let's Go trade pictograms to complete your pending request.";
        target[TwitchLocalizationKeys.LgpeHelp] = es ? "Usa {0}trade <set de Showdown> y envía los tres pictogramas de tu código de Let's Go por susurro (por ejemplo, Pikachu Eevee Bulbasaur). {0}queue muestra tu posición. {0}cancel cancela tu solicitud." : "Use {0}trade <Showdown set>, then whisper your three Let's Go trade pictograms (for example, Pikachu Eevee Bulbasaur). {0}queue shows your position. {0}cancel cancels your request.";
        target[TwitchLocalizationKeys.LgpeCode] = es ? "Tu código de pictogramas es {0}." : "Your pictogram code is {0}.";
        target[TwitchLocalizationKeys.LgpeCodeUnavailable] = es ? "Tu código de pictogramas no está disponible." : "Your pictogram code is not available.";
        target[TwitchLocalizationKeys.AlreadyQueued] = es ? "Ya estás en la cola." : "You are already in the queue.";
        target[TwitchLocalizationKeys.WaitingListFull] = es ? "La lista de espera de Twitch está llena. Inténtalo más tarde." : "The Twitch waiting list is full. Try again later.";
        target[TwitchLocalizationKeys.WhisperCode] = es ? "Envía tu código de intercambio de ocho dígitos por susurro para completar tu solicitud." : "Whisper your eight-digit trade code to complete your pending request.";
        target[TwitchLocalizationKeys.NotQueued] = es ? "Actualmente no estás en la cola." : "You are not currently in the queue.";
        target[TwitchLocalizationKeys.PendingCanceled] = es ? "Se canceló tu solicitud pendiente." : "Your pending request was canceled.";
        target[TwitchLocalizationKeys.PrivacyCode] = es ? "Por tu privacidad, tu código solo está disponible por susurro." : "For your privacy, your code is only available in whispers.";
        target[TwitchLocalizationKeys.SudoOnly] = es ? "¡Este comando está reservado para usuarios sudo!" : "This command is locked for sudo users only!";
        target[TwitchLocalizationKeys.Cleared] = es ? "¡Se vaciaron todas las colas!" : "Cleared all queues!";
        target[TwitchLocalizationKeys.PoolReloaded] = es ? "Lista recargada desde la carpeta. Cantidad: {0}" : "Reloaded from folder. Pool count: {0}";
        target[TwitchLocalizationKeys.PoolReloadFailed] = es ? "No se pudo recargar la lista desde la carpeta." : "Failed to reload from folder.";
        target[TwitchLocalizationKeys.PoolCount] = es ? "La lista contiene: {0}" : "The pool count is: {0}";
        target[TwitchLocalizationKeys.QueueEnabled] = es ? "Los usuarios ya pueden unirse a la cola de intercambios." : "Users are now able to join the trade queue.";
        target[TwitchLocalizationKeys.QueueDisabled] = es ? "Los usuarios no pueden unirse a la cola de intercambios hasta que se vuelva a habilitar." : "Users cannot join the trade queue until it is turned back on.";
        target[TwitchLocalizationKeys.NoPending] = es ? "No tienes ninguna solicitud pendiente. Usa primero el comando de intercambio." : "No pending request. Start with the trade command first.";
        target[TwitchLocalizationKeys.QueueUnavailable] = es ? "La cola está cerrada o llena. Inténtalo de nuevo." : "The queue is currently closed or full. Please try again.";
        target[TwitchLocalizationKeys.QueueAdded] = es ? "Solicitud añadida a la cola de intercambios. {0}" : "Added to the trade queue. {0}";
        target[TwitchLocalizationKeys.QueuePosition] = es ? "Posición: {0}/{1} (ID {2})" : "Position: {0}/{1} (ID {2})";
        target[TwitchLocalizationKeys.EstimatedWait] = es ? " Espera estimada: {0:F1} min." : " Estimated wait: {0:F1} min.";
        target[TwitchLocalizationKeys.QueuePokemon] = es ? " Recibirás: {0}." : " Receiving: {0}.";
        target[TwitchLocalizationKeys.QueueStatusBatch] = es ? " (Intercambio {0}/{1})" : " (Trade {0}/{1})";
        target[TwitchLocalizationKeys.BlockedItem] = es ? "Intercambio bloqueado: el objeto equipado no se puede intercambiar." : "Trade blocked: the held item cannot be traded.";
        target[TwitchLocalizationKeys.QueueFull] = es ? "La cola está llena. Inténtalo de nuevo." : "The queue is full. Please try again.";
        target[TwitchLocalizationKeys.QueueRemoved] = es ? "Se eliminó tu solicitud de la cola." : "Removed you from the queue.";
        target[TwitchLocalizationKeys.Processing] = es ? "Tu intercambio se está procesando. No se pudo eliminar." : "Your trade is currently processing. It could not be removed.";
        target[TwitchLocalizationKeys.ProcessingRemoved] = es ? "Tu intercambio se estaba procesando y se eliminó de la cola." : "Your trade was processing and has been removed from the queue.";
        target[TwitchLocalizationKeys.Code] = es ? "Tu código de intercambio es {0:0000 0000}." : "Your trade code is {0:0000 0000}.";
        target[TwitchLocalizationKeys.NotAccepting] = es ? "Lo siento, no estoy aceptando solicitudes de intercambio en este momento." : "Sorry, I am not currently accepting queue requests!";
        target[TwitchLocalizationKeys.InvalidSet] = es ? "@{0}: El set de Pokémon Showdown está vacío o no es válido." : "@{0}: Invalid or empty Pokémon Showdown set.";
        target[TwitchLocalizationKeys.InvalidSpecies] = es ? "@{0}: Introduce un set válido de Pokémon Showdown después del comando de intercambio." : "@{0}: Enter a valid Pokémon Showdown set after the trade command.";
        target[TwitchLocalizationKeys.InvalidLines] = es ? "@{0}: No se pudieron interpretar algunas líneas de tu set de Showdown: {1}" : "@{0}: Some lines in your Showdown set could not be parsed: {1}";
        target[TwitchLocalizationKeys.EggFailed] = es ? "@{0}: No se pudo generar el huevo." : "@{0}: Failed to generate the egg.";
        target[TwitchLocalizationKeys.BlockedPokemon] = es ? "@{0}: Este Pokémon no se puede intercambiar." : "@{0}: This Pokémon cannot be traded.";
        target[TwitchLocalizationKeys.PendingAdded] = es ? "@{0}: Solicitud añadida a la lista de espera. Envíame tu código de intercambio de ocho dígitos por susurro en un máximo de dos minutos. ¡No lo publiques en el chat!" : "@{0}: Added to the waiting list. Whisper your eight-digit trade code to me within two minutes. Do not post it in chat!";
        target[TwitchLocalizationKeys.LegalTimeout] = es ? "@{0}: Se agotó el tiempo para generar el set." : "@{0}: The set took too long to generate.";
        target[TwitchLocalizationKeys.LegalFailed] = es ? "@{0}: No se pudo legalizar el Pokémon." : "@{0}: Unable to legalize the Pokémon.";
        target[TwitchLocalizationKeys.UnexpectedTrade] = es ? "@{0}: Ocurrió un problema inesperado." : "@{0}: An unexpected problem occurred.";
        target[TwitchLocalizationKeys.OutgoingFull] = es ? "La cola de mensajes salientes de Twitch está llena." : "Twitch outgoing message queue is full.";
        target[TwitchLocalizationKeys.Throttled] = es ? "Se limitó el envío de un mensaje de Twitch." : "Twitch message throttled.";
        target[TwitchLocalizationKeys.MessageFailed] = es ? "Error al enviar un mensaje de Twitch ({0}); no se publicó en otro lugar." : "Twitch message failed ({0}); not posted elsewhere.";
        target[TwitchLocalizationKeys.Help] = es ? "Usa {0}trade <set de Showdown> y envía tu código de intercambio de ocho dígitos por susurro. {0}queue muestra tu posición. {0}cancel cancela tu solicitud." : "Use {0}trade <Showdown set>, then whisper your eight-digit trade code. {0}queue shows your position. {0}cancel cancels your request.";
        target[TwitchLocalizationKeys.Donate] = es ? "Enlace de donaciones: {0}" : "Donation link: {0}";
        target[TwitchLocalizationKeys.Discord] = es ? "Servidor de Discord: {0}" : "Discord server: {0}";
        target[TwitchLocalizationKeys.TradeCanceled] = es ? "@{0}: Intercambio cancelado: {1}." : "@{0}: Trade canceled: {1}.";
        target[TwitchLocalizationKeys.TradeFinished] = es ? "@{0}: ¡Intercambio completado!" : "@{0}: Trade finished!";
        target[TwitchLocalizationKeys.TradeFinishedPokemon] = es ? "@{0}: ¡Intercambio completado! ¡Disfruta de tu {1}!" : "@{0}: Trade finished. Enjoy your {1}!";
        target[TwitchLocalizationKeys.BatchFinished] = es ? "@{0}: ¡Se completaron los {1} intercambios! ¡Gracias por intercambiar!" : "@{0}: All {1} trades completed! Thank you for trading!";
        target[TwitchLocalizationKeys.BatchProgress] = es ? "@{0}: ¡Intercambio {1}/{2} completado!" : "@{0}: Trade {1}/{2} completed!";
        target[TwitchLocalizationKeys.TradeInitializing] = es ? "@{0} (ID: {1}): Preparando tu intercambio{2}. Ten todo listo. Busca con el código que me enviaste por susurro." : "@{0} (ID: {1}): Initializing your trade{2}. Please be ready. Search using the code you whispered to me.";
        target[TwitchLocalizationKeys.TradeSearching] = es ? "@{0}: ¡Te estoy esperando! Mi nombre en el juego es {1}." : "@{0}: I am waiting for you! My in-game name is {1}.";
        target[TwitchLocalizationKeys.SearchCode] = es ? " Busca con el código que me enviaste por susurro." : " Search using the code you whispered to me.";
        target[TwitchLocalizationKeys.FileDetails] = es ? "Detalles de {0}: {1}" : "Details for {0}: {1}";
        target[TwitchLocalizationKeys.TokenWrongUser] = es ? "El token de Twitch pertenece a otro usuario." : "Twitch token belongs to a different username.";
        target[TwitchLocalizationKeys.TokenScopes] = es ? "El token de Twitch necesita los permisos user:read:chat, user:write:chat y user:manage:whispers." : "Twitch token needs user:read:chat, user:write:chat and user:manage:whispers scopes.";
        target[TwitchLocalizationKeys.ChannelMissing] = es ? "No se encontró el canal de Twitch." : "Twitch channel not found.";
        target[TwitchLocalizationKeys.ReconnectHost] = es ? "Servidor de reconexión de Twitch inesperado." : "Unexpected Twitch reconnect host.";
        target[TwitchLocalizationKeys.SubscriptionRevoked] = es ? "Twitch revocó una suscripción de EventSub; revisa la autorización." : "Twitch revoked an EventSub subscription; check authorization.";
        target[TwitchLocalizationKeys.WelcomeMissing] = es ? "Twitch no envió el mensaje de bienvenida." : "Twitch did not send a welcome message.";
        target[TwitchLocalizationKeys.InvalidEvent] = es ? "Twitch EventSub se cerró o devolvió un mensaje no válido." : "Twitch EventSub closed or returned an invalid message.";
        target[TwitchLocalizationKeys.ChatRejected] = es ? "Twitch rechazó un mensaje del chat." : "Twitch rejected a chat message.";
        target[TwitchLocalizationKeys.TokenInvalid] = es ? "Twitch rechazó el token de acceso (HTTP {0}). Vuelve a autorizar la cuenta del bot." : "Twitch rejected the access token (HTTP {0}). Reauthorize the bot account.";
        target[TwitchLocalizationKeys.HttpFailure] = es ? "Error de Twitch en {0} (HTTP {1})." : "Twitch {0} failed (HTTP {1}).";
        target[TwitchLocalizationKeys.SharedUnavailable] = es ? "La conexión compartida de Twitch no está disponible. Volviendo a conectar." : "The shared Twitch connection is unavailable. Reconnecting.";
        target[TwitchLocalizationKeys.SharedDuplicate] = es ? "Ya hay una instancia de Twitch para este juego, canal y prefijo. Usa un prefijo o canal distinto." : "A Twitch instance already uses this game, channel and prefix. Use a different prefix or channel.";
        target[TwitchLocalizationKeys.SharedChooseGame] = es ? "Elige un juego: {0}. Ejemplo: {1} trade Pikachu. Para el código privado, escribe el selector del juego seguido del código." : "Choose a game: {0}. Example: {1} trade Pikachu. For a private code, whisper the game selector followed by the code.";
    }
}
