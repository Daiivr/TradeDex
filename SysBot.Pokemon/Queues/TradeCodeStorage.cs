using SysBot.Base;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.IO;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Globalization;

namespace SysBot.Pokemon;

public class TradeCodeStorage
{
    private const string FileName = "tradecodes.json";
    private const int MaxRecentTradeFiles = 25;
    private const int MaxTradeHistory = 100;
    private readonly string _filePath;
    private readonly string _mutexName;

    public class TradeCodeDetails
    {
        [JsonConverter(typeof(TradeCodeStringConverter))]
        public string Code { get; set; } = string.Empty;
        public string? OT { get; set; }
        public int TID { get; set; }
        public int SID { get; set; }
        public int? Language { get; set; }
        public byte? Gender { get; set; }
        public string? Quote { get; set; }
        public string? LastTrade { get; set; }
        public DateTimeOffset? LastTradeAt { get; set; }
        public int TradeCount { get; set; }
        public List<ReceivedTradeFile> RecentTradeFiles { get; set; } = new();
        public List<TradeHistoryEntry> TradeHistory { get; set; } = new();
    }

    public sealed class ReceivedTradeFile
    {
        public string Id { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string Pokemon { get; set; } = string.Empty;
        public string DataBase64 { get; set; } = string.Empty;
        public DateTimeOffset ReceivedAt { get; set; }
    }

    public sealed class TradeHistoryEntry
    {
        public string Id { get; set; } = string.Empty;
        public string SentPokemon { get; set; } = string.Empty;
        public string ReceivedPokemon { get; set; } = string.Empty;
        public string ReceivedFileId { get; set; } = string.Empty;
        public string GameMode { get; set; } = string.Empty;
        public string TradeType { get; set; } = "specific";
        public DateTimeOffset CompletedAt { get; set; } = DateTimeOffset.UtcNow;
    }

    private sealed class TradeCodeStringConverter : JsonConverter<string>
    {
        public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return reader.TokenType switch
            {
                JsonTokenType.String => NormalizeCode(reader.GetString()),
                JsonTokenType.Number => reader.TryGetInt32(out var value) ? value.ToString("D8") : NormalizeCode(reader.GetDouble().ToString()),
                JsonTokenType.Null => string.Empty,
                _ => throw new JsonException($"Unsupported trade code token: {reader.TokenType}")
            };
        }

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(NormalizeCode(value));
        }
    }

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public TradeCodeStorage(string? filePath = null)
    {
        _filePath = Path.GetFullPath(filePath ?? FileName);
        var mutexPath = OperatingSystem.IsWindows() ? _filePath.ToUpperInvariant() : _filePath;
        _mutexName = "TradeDex.TradeCodes." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(mutexPath)));
    }

    // All read-modify-write operations share this lock, including separate processes using the same file.
    // Never overwrite unreadable data: callers can report an error instead of silently losing history.
    private TResult WithData<TResult>(Func<Dictionary<ulong, TradeCodeDetails>, TResult> action, bool write = false)
    {
        using var mutex = new Mutex(false, _mutexName);
        bool acquired = false;
        try
        {
            try { acquired = mutex.WaitOne(TimeSpan.FromSeconds(10)); }
            catch (AbandonedMutexException) { acquired = true; }
            if (!acquired) throw new IOException("Trade profile store is busy.");
            var data = File.Exists(_filePath)
                ? JsonSerializer.Deserialize<Dictionary<ulong, TradeCodeDetails>>(File.ReadAllText(_filePath), SerializerOptions)
                    ?? throw new JsonException("Trade profile store is empty or invalid.")
                : new Dictionary<ulong, TradeCodeDetails>();

            var result = action(data);
            if (write) SaveAtomically(data);
            return result;
        }
        finally
        {
            if (acquired) mutex.ReleaseMutex();
        }
    }

    private void SaveAtomically(Dictionary<ulong, TradeCodeDetails> data)
    {
        var temporary = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, data, SerializerOptions);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, _filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private static TradeCodeDetails GetOrCreate(Dictionary<ulong, TradeCodeDetails> data, ulong id)
    {
        if (!data.TryGetValue(id, out var details))
            data[id] = details = new TradeCodeDetails();
        return details;
    }

    private static int EnsureCode(TradeCodeDetails details)
    {
        if (!int.TryParse(NormalizeCode(details.Code), out var code))
            code = GenerateRandomTradeCode();
        details.Code = code.ToString("D8", CultureInfo.InvariantCulture);
        return code;
    }

    // Preserve the historical Discord/Twitch behavior. The web portal uses the non-counting method
    // and records a completed trade exactly when the notifier reports success.
    public int GetTradeCode(ulong trainerID) => WithData(data =>
    {
        var details = GetOrCreate(data, trainerID);
        var code = EnsureCode(details);
        details.TradeCount++;
        return code;
    }, write: true);

    public int GetOrCreateTradeCode(ulong trainerID) => WithData(data => EnsureCode(GetOrCreate(data, trainerID)), write: true);

    public bool SetTradeCode(ulong trainerID, int tradeCode) => WithData(data =>
    {
        var details = GetOrCreate(data, trainerID);
        if (!string.IsNullOrWhiteSpace(details.Code)) return false;
        details.Code = tradeCode.ToString("D8", CultureInfo.InvariantCulture);
        return true;
    }, write: true);

    public bool UpdateTradeCode(ulong trainerID, int newTradeCode) => WithData(data =>
    {
        if (!data.TryGetValue(trainerID, out var details)) return false;
        details.Code = newTradeCode.ToString("D8", CultureInfo.InvariantCulture);
        return true;
    }, write: true);

    private static int GenerateRandomTradeCode() => new TradeSettings().GetRandomTradeCode();

    private static string NormalizeCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return string.Empty;
        var digits = code.Trim();
        return int.TryParse(digits, out var value) ? value.ToString("D8", CultureInfo.InvariantCulture) : digits;
    }

    public bool DeleteTradeCode(ulong trainerID) => WithData(data =>
    {
        if (!data.TryGetValue(trainerID, out var details) || string.IsNullOrWhiteSpace(details.Code)) return false;
        details.Code = string.Empty;
        return true;
    }, write: true);

    public int GetTradeCount(ulong trainerID) => WithData(data => data.TryGetValue(trainerID, out var details) ? details.TradeCount : 0);

    public TradeCodeDetails? GetTradeDetails(ulong trainerID) => WithData(data => data.GetValueOrDefault(trainerID));

    public IReadOnlyDictionary<ulong, TradeCodeDetails> GetAllTradeDetails() => WithData(data => data);

    public void UpdateQuote(ulong trainerID, string? quote) => WithData(data =>
    {
        GetOrCreate(data, trainerID).Quote = string.IsNullOrWhiteSpace(quote) ? null : quote.Trim();
        return true;
    }, write: true);

    public void UpdateTradeDetails(ulong trainerID, string ot, int tid, int sid, string? quote = null, int? language = null, byte? gender = null) => WithData(data =>
    {
        var details = GetOrCreate(data, trainerID);
        details.OT = ot;
        details.TID = tid;
        details.SID = sid;
        if (quote is not null) details.Quote = quote;
        if (language.HasValue) details.Language = language;
        if (gender.HasValue) details.Gender = gender;
        return true;
    }, write: true);

    public void RecordLastTrade(ulong trainerID, string lastTrade) => WithData(data =>
    {
        var details = GetOrCreate(data, trainerID);
        details.LastTrade = lastTrade;
        details.LastTradeAt = DateTimeOffset.UtcNow;
        return true;
    }, write: true);

    private static string AddReceivedFile(TradeCodeDetails details, string fileName, string pokemon, byte[] data)
    {
        if (data.Length == 0) return string.Empty;
        details.RecentTradeFiles ??= new();
        var id = Guid.NewGuid().ToString("N");
        details.RecentTradeFiles.Insert(0, new ReceivedTradeFile
        {
            Id = id,
            FileName = Path.GetFileName(fileName),
            Pokemon = pokemon,
            DataBase64 = Convert.ToBase64String(data),
            ReceivedAt = DateTimeOffset.UtcNow
        });
        if (details.RecentTradeFiles.Count > MaxRecentTradeFiles)
            details.RecentTradeFiles.RemoveRange(MaxRecentTradeFiles, details.RecentTradeFiles.Count - MaxRecentTradeFiles);
        return id;
    }

    public void RecordReceivedTradeFile(ulong trainerID, string fileName, string pokemon, byte[] data)
    {
        if (data.Length == 0) return;
        WithData(profiles =>
        {
            AddReceivedFile(GetOrCreate(profiles, trainerID), fileName, pokemon, data);
            return true;
        }, write: true);
    }

    public sealed record CompletedWebTrade(string SentPokemon, string ReceivedFileName, string ReceivedPokemon, byte[] ReceivedData);

    public void RecordCompletedWebTrade(ulong trainerID, string sentPokemon, string receivedFileName, string receivedPokemon, byte[] receivedData, string gameMode = "", string tradeType = "specific") =>
        RecordCompletedWebBatch(trainerID, [new CompletedWebTrade(sentPokemon, receivedFileName, receivedPokemon, receivedData)], gameMode, tradeType);

    public void RecordCompletedWebBatch(ulong trainerID, IReadOnlyList<CompletedWebTrade> completed, string gameMode, string tradeType)
    {
        if (completed.Count == 0) return;
        WithData(data =>
        {
            var details = GetOrCreate(data, trainerID);
            foreach (var trade in completed)
            {
                details.TradeCount++;
                details.LastTrade = trade.SentPokemon;
                details.LastTradeAt = DateTimeOffset.UtcNow;
                var fileId = AddReceivedFile(details, trade.ReceivedFileName, trade.ReceivedPokemon, trade.ReceivedData);
                details.TradeHistory ??= new();
                details.TradeHistory.Insert(0, new TradeHistoryEntry
                {
                    Id = Guid.NewGuid().ToString("N"),
                    SentPokemon = trade.SentPokemon,
                    ReceivedPokemon = trade.ReceivedPokemon,
                    ReceivedFileId = fileId,
                    GameMode = gameMode,
                    TradeType = tradeType,
                    CompletedAt = details.LastTradeAt.Value
                });
            }
            if (details.TradeHistory.Count > MaxTradeHistory)
                details.TradeHistory.RemoveRange(MaxTradeHistory, details.TradeHistory.Count - MaxTradeHistory);
            return true;
        }, write: true);
    }

    public IReadOnlyList<ReceivedTradeFile> GetRecentTradeFiles(ulong trainerID) => WithData<IReadOnlyList<ReceivedTradeFile>>(data =>
        data.TryGetValue(trainerID, out var details) && details.RecentTradeFiles is not null
            ? details.RecentTradeFiles.GetRange(0, Math.Min(MaxRecentTradeFiles, details.RecentTradeFiles.Count))
            : Array.Empty<ReceivedTradeFile>());

    public ReceivedTradeFile? GetRecentTradeFile(ulong trainerID, string id) => WithData(data =>
        data.TryGetValue(trainerID, out var details) ? details.RecentTradeFiles?.Find(file => string.Equals(file.Id, id, StringComparison.Ordinal)) : null);
}
