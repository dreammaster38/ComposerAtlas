// Copyright (c) 2026 Thomas Guenther
//
// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.
//
// See the "License" section in README.md for details.

namespace ComposerAtlas.Core.Export;

public static class CubaseSendLevel
{
    /// <summary>Matches the fader positions that Cubase Pro 15 exports for sends from -60 to 0 dB.</summary>
    public static double FaderValue(double gain) => gain > 0.5 ? 11520 + 14336 * gain : 18688 * Math.Sqrt(2 * gain);
}
