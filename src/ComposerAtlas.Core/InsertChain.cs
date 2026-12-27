// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core;

/// <summary>
/// An effect in an insert slot. The DAW adapter reads and writes the state. Without one the export loads the default state.
/// </summary>
public sealed record InsertEffect(string PluginName, string ClassId,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? State = null)
{
    // Read by screen readers.
    public override string ToString() => PluginName;
}

/// <summary>The insert effects of one channel in signal order. Two chains with the same effects are equal.</summary>
public sealed record InsertChain(IReadOnlyList<InsertEffect> Effects)
{
    public const int MaxEffects = 16;
    /// <summary>The reverb takes the first slot of a hall channel.</summary>
    public const int MaxHallEffects = MaxEffects - 1;

    public static InsertChain Empty { get; } = new([]);

    public bool Equals(InsertChain? other) => other is not null && Effects.SequenceEqual(other.Effects);

    public override int GetHashCode() => Effects.Aggregate(0, (hash, effect) => HashCode.Combine(hash, effect));

    public override string ToString() => string.Join(", ", Effects.Select(effect => effect.PluginName));

    internal void Validate(int limit = MaxEffects)
    {
        if (Effects.Count > limit)
            throw new InvalidDataException($"A channel takes at most {limit} insert effects.");
        if (Effects.Any(effect => effect is null || string.IsNullOrWhiteSpace(effect.PluginName) || !Guid.TryParseExact(effect.ClassId, "N", out _)))
            throw new InvalidDataException("An insert effect needs a name and a valid VST3 class.");
    }
}

/// <summary>Settings of an output group. Tracks refer to the group by its name.</summary>
public sealed record GroupChannel(string Name, InsertChain Inserts);
