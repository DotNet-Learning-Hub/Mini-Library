#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace FileDbKit;

/// <summary>
/// A small, synchronous, file-backed context for educational console projects.
/// Targets .NET 8 or later; no NuGet packages required.
/// One JSON file per entity. A public Id property identifies each entity.
/// Not thread-safe; use a single context/writer per database directory.
/// </summary>
public class FileDbContext
{
    private readonly Dictionary<string, IFileDbSet> _sets =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly JsonSerializerOptions _options;

    public string DatabasePath { get; }

    public FileDbContext(string databasePath, JsonSerializerOptions? options = null)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
            throw new ArgumentException("A database path is required.", nameof(databasePath));

        DatabasePath = Path.GetFullPath(databasePath);
        _options = options == null
            ? new JsonSerializerOptions { WriteIndented = true }
            : new JsonSerializerOptions(options);

        FileDbIO.Run(DatabasePath, () => Directory.CreateDirectory(DatabasePath));
    }

    /// <summary>
    /// Registers or returns a set. Use a simple folder name such as "users".
    /// Calling Set repeatedly with the same name and type returns the same instance.
    /// </summary>
    public FileDbSet<T> Set<T>(string? name = null) where T : class
    {
        name ??= typeof(T).Name;
        ValidateName(name);

        if (_sets.TryGetValue(name, out IFileDbSet? existing))
        {
            if (existing is FileDbSet<T> typed)
                return typed;

            throw new InvalidOperationException(
                $"Set '{name}' is already registered for another entity type.");
        }

        // Normalized names also avoid distinct folders for Users/users on Linux.
        string folder = Path.Combine(DatabasePath, name.ToLowerInvariant());
        var set = new FileDbSet<T>(folder, _options);
        _sets.Add(name, set);
        return set;
    }

    /// <summary>
    /// Persists pending Add/Update/Remove operations in all registered sets.
    /// Returns the number of entity changes successfully written. This is NOT a
    /// multi-file transaction. If a later write fails, earlier writes stay saved.
    /// </summary>
    public int SaveChanges()
    {
        int saved = 0;
        foreach (var set in _sets.Values)
            saved += set.SavePendingChanges();
        return saved;
    }

    internal void Persist(Action stageChange)
    {
        bool saved = false;
        try
        {
            stageChange();
            SaveChanges();
            saved = true;
        }
        finally
        {
            if (!saved)
                DiscardChanges();
        }
    }

    public bool HasChanges => _sets.Values.Any(set => set.HasChanges);

    /// <summary>Discards unsaved operations; does not undo committed file writes.</summary>
    public void DiscardChanges()
    {
        foreach (var set in _sets.Values)
            set.DiscardPendingChanges();
    }

    private static void ValidateName(string name)
    {
        // Simple portable folder names; prevent path traversal and Windows device names.
        if (name.Length == 0 || name.Length > 80 ||
            !name.All(c => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                           (c >= '0' && c <= '9') || c == '_' || c == '-'))
            throw new ArgumentException("Set names must contain only letters, digits, _ or -.", nameof(name));

        string upper = name.ToUpperInvariant();
        if (upper is "CON" or "PRN" or "AUX" or "NUL" ||
            (upper.Length == 4 && (upper.StartsWith("COM", StringComparison.Ordinal) ||
                                   upper.StartsWith("LPT", StringComparison.Ordinal)) &&
             upper[3] >= '0' && upper[3] <= '9'))
            throw new ArgumentException("This set name is reserved by the operating system.", nameof(name));
    }
}

/// <summary>
/// A DbSet-like collection with deferred, streaming LINQ to Objects.
/// Find reads a single file by Id. Arbitrary Where/Select queries scan records
/// one at a time; they are not translated into SQL and are not indexed.
/// Entities read from disk are detached: call Update explicitly after editing.
/// </summary>
public sealed class FileDbSet<T> : IEnumerable<T>, IFileDbSet where T : class
{
    private readonly string _folder;
    private readonly JsonSerializerOptions _options;
    private readonly PropertyInfo _idProperty;
    private readonly Dictionary<string, PendingChange> _pending = new(StringComparer.Ordinal);

    private enum ChangeKind { Add, Update, Delete }

    private sealed class PendingChange
    {
        public ChangeKind Kind { get; }
        public T? Entity { get; }

        public PendingChange(ChangeKind kind, T? entity = null)
        {
            Kind = kind;
            Entity = entity;
        }
    }

    internal FileDbSet(string folder, JsonSerializerOptions options)
    {
        _folder = folder;
        _options = options;
        _idProperty = typeof(T).GetProperty("Id", BindingFlags.Public | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"{typeof(T).Name} must have a public Id property.");

        Type type = _idProperty.PropertyType;
        if (_idProperty.GetMethod?.IsPublic != true || _idProperty.GetIndexParameters().Length != 0 ||
            (type != typeof(int) && type != typeof(long) && type != typeof(Guid) && type != typeof(string)))
            throw new InvalidOperationException(
                $"{typeof(T).Name}.Id must be a readable int, long, Guid or string property.");

        FileDbIO.Run(_folder, () => Directory.CreateDirectory(_folder));
    }

    public bool HasChanges => _pending.Count != 0;

    /// <summary>Direct key lookup; reads at most one committed entity file.</summary>
    public T? Find(object id)
    {
        string key = KeyFromId(id);
        if (_pending.TryGetValue(key, out var change))
            return change.Kind == ChangeKind.Delete ? null : change.Entity;

        return ReadEntity(PathFor(key), key, missingIsNull: true);
    }

    /// <summary>Stages an insert. Assign a non-default, unique Id before adding.</summary>
    public void Add(T entity)
    {
        string key = KeyFromEntity(entity);
        if (_pending.ContainsKey(key) || FileExists(PathFor(key)))
            throw new InvalidOperationException($"An entity with Id '{_idProperty.GetValue(entity)}' already exists or has a pending change.");

        _pending.Add(key, new PendingChange(ChangeKind.Add, entity));
    }

    public void AddRange(IEnumerable<T> entities)
    {
        ArgumentNullException.ThrowIfNull(entities);
        foreach (T entity in entities)
            Add(entity);
    }

    /// <summary>Stages a full replacement; required after changing a detached entity.</summary>
    public void Update(T entity)
    {
        string key = KeyFromEntity(entity);
        if (_pending.TryGetValue(key, out var change))
        {
            if (change.Kind == ChangeKind.Delete)
                throw new InvalidOperationException("Cannot update an entity pending deletion.");

            _pending[key] = new PendingChange(change.Kind, entity);
            return;
        }

        if (!FileExists(PathFor(key)))
            throw new InvalidOperationException("Cannot update an entity that does not exist.");

        _pending.Add(key, new PendingChange(ChangeKind.Update, entity));
    }

    public bool Remove(T entity) => RemoveByKey(KeyFromEntity(entity));

    public bool Remove(object id) => RemoveByKey(KeyFromId(id));

    private bool RemoveByKey(string key)
    {
        if (_pending.TryGetValue(key, out var change))
        {
            if (change.Kind == ChangeKind.Delete)
                return false;

            if (change.Kind == ChangeKind.Add)
                _pending.Remove(key); // add + remove before saving = no file operation
            else
                _pending[key] = new PendingChange(ChangeKind.Delete);

            return true;
        }

        if (!FileExists(PathFor(key)))
            return false;

        _pending.Add(key, new PendingChange(ChangeKind.Delete));
        return true;
    }

    public IEnumerator<T> GetEnumerator() => Enumerate().GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private IEnumerable<T> Enumerate()
    {
        // Snapshot only pending changes, NOT the committed collection.
        // Avoid changing this context or its files while enumerating a query.
        var pending = new Dictionary<string, PendingChange>(_pending, StringComparer.Ordinal);

        // Directory.EnumerateFiles is lazy. Each JSON entity is read separately.
        foreach (string path in EnumeratePaths())
        {
            string key = Path.GetFileNameWithoutExtension(path);
            if (pending.ContainsKey(key))
                continue; // staged updates/deletes override the committed version

            T entity = ReadEntity(path, key, missingIsNull: false)!;
            yield return entity;
        }

        // Include unsaved additions and replacements in queries.
        foreach (var change in pending.Values)
        {
            if (change.Kind != ChangeKind.Delete)
                yield return change.Entity!;
        }
    }

    private IEnumerable<string> EnumeratePaths()
    {
        using var iterator = FileDbIO.Run(_folder, () =>
            Directory.EnumerateFiles(_folder, "*.json", SearchOption.TopDirectoryOnly).GetEnumerator());

        while (FileDbIO.Run(_folder, () => iterator.MoveNext()))
            yield return iterator.Current;
    }

    int IFileDbSet.SavePendingChanges()
    {
        int saved = 0;
        // Snapshot keys only so successful operations can be removed from the queue.
        foreach (string key in _pending.Keys.ToArray())
        {
            PendingChange change = _pending[key];
            string path = PathFor(key);

            if (change.Kind == ChangeKind.Delete)
            {
                FileDbIO.Run(path, () => File.Delete(path));
            }
            else
            {
                T entity = change.Entity!;
                if (!StringComparer.Ordinal.Equals(key, KeyFromEntity(entity)))
                    throw new InvalidOperationException("An entity's Id must not change after it is added or updated.");

                WriteEntity(path, entity, overwrite: change.Kind == ChangeKind.Update);
            }

            // Successful changes are removed even if a later change fails.
            _pending.Remove(key);
            saved++;
        }
        return saved;
    }

    void IFileDbSet.DiscardPendingChanges() => _pending.Clear();

    private string PathFor(string key) => Path.Combine(_folder, key + ".json");

    private string KeyFromEntity(T entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        object? id = _idProperty.GetValue(entity);
        if (id == null)
            throw new ArgumentException("Entity Id must not be null.", nameof(entity));
        return KeyFromId(id);
    }

    private string KeyFromId(object id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (id.GetType() != _idProperty.PropertyType)
            throw new ArgumentException($"Id must be of type {_idProperty.PropertyType.Name}.", nameof(id));

        // Numeric and Guid file names are readable. String keys are hashed to
        // avoid invalid file names, path traversal and case-folding collisions.
        return id switch
        {
            int number when number != 0 => number.ToString(CultureInfo.InvariantCulture),
            long number when number != 0 => number.ToString(CultureInfo.InvariantCulture),
            Guid guid when guid != Guid.Empty => guid.ToString("D"),
            string text when !string.IsNullOrWhiteSpace(text) =>
                "s-" + Convert.ToHexString(SHA256.HashData(new UTF8Encoding(false, true).GetBytes(text))),
            _ => throw new ArgumentException("Assign a non-default Id before using an entity.", nameof(id))
        };
    }

    private static bool FileExists(string path)
    {
        return FileDbIO.Run(path, () =>
        {
            try
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.Directory) != 0)
                    throw new IOException("Expected a JSON file but found a directory.");
                return true;
            }
            catch (FileNotFoundException)
            {
                return false;
            }
        });
    }

    private T? ReadEntity(string path, string expectedKey, bool missingIsNull)
    {
        return FileDbIO.Run<T?>(path, () =>
        {
            try
            {
                using var stream = File.OpenRead(path);
                T entity = JsonSerializer.Deserialize<T>(stream, _options)
                    ?? throw new JsonException("Entity JSON cannot be null.");

                string actualKey;
                try
                {
                    actualKey = KeyFromEntity(entity);
                }
                catch (ArgumentException ex)
                {
                    throw new JsonException("Stored entity has an invalid Id.", ex);
                }

                if (!StringComparer.Ordinal.Equals(expectedKey, actualKey))
                    throw new JsonException("Stored entity Id does not match the file name.");

                return entity;
            }
            catch (FileNotFoundException) when (missingIsNull)
            {
                return null;
            }
        });
    }

    private void WriteEntity(string path, T entity, bool overwrite)
    {
        FileDbIO.Run(path, () =>
        {
            if (overwrite && !FileExists(path))
                throw new IOException("Cannot replace a missing entity file.");

            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                // Write to a temporary file before replacing the original.
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    JsonSerializer.Serialize(stream, entity, _options);
                    stream.Flush(flushToDisk: true);
                }

                File.Move(temporary, path, overwrite);
            }
            finally
            {
                // Best-effort cleanup; never hide the original storage exception.
                try { File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        });
    }
}

// Public only because FileDbSet<T> implements it; the context uses this interface
// to manage differently typed sets without exposing their generic arguments.
public interface IFileDbSet
{
    bool HasChanges { get; }
    int SavePendingChanges();
    void DiscardPendingChanges();
}

/// <summary>Wraps file and JSON failures and preserves their original cause.</summary>
public sealed class FileDbException : Exception
{
    public string FilePath { get; }

    public FileDbException(string path, Exception innerException)
        : base($"File database operation failed: {path}", innerException)
    {
        FilePath = path;
    }
}

internal static class FileDbIO
{
    internal static TResult Run<TResult>(string path, Func<TResult> operation)
    {
        try { return operation(); }
        catch (IOException ex) { throw new FileDbException(path, ex); }
        catch (UnauthorizedAccessException ex) { throw new FileDbException(path, ex); }
        catch (JsonException ex) { throw new FileDbException(path, ex); }
        catch (NotSupportedException ex) { throw new FileDbException(path, ex); }
    }

    internal static void Run(string path, Action operation)
    {
        Run(path, () => { operation(); return true; });
    }
}
