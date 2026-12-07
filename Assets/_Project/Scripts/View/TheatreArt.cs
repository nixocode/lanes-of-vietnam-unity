using System;
using UnityEngine;

namespace LanesOfVietnam.View
{
    /// <summary>
    /// What of a theatre only its own maps draw, kept out of the game's download and fetched when one of its maps is
    /// chosen (PLAN §12.82): the lowlands' bamboo tower, sluice gates and cart, their atlas, the bridge's planks and the
    /// rice. Meshes and textures only. A material would bring a copy of its shader into the bundle with it, built apart
    /// from the game's and never warmed up; so the materials stay in the game, without these textures, and the theatre
    /// gives copies of them the textures when it has them (<see cref="Theatre.Take"/>).
    ///
    /// SceneBuilder makes it (Assets/_Project/Art/Theatres/&lt;bundle&gt;.asset) and Build puts it in a bundle beside the
    /// build, StreamingAssets/Theatres/&lt;bundle&gt;. In the editor it is read from the project as it is.
    /// </summary>
    public sealed class TheatreArt : ScriptableObject
    {
        /// <summary>A texture, and the material (by name) and property it goes on.</summary>
        [Serializable]
        public struct Binding
        {
            public string Material;
            public string Property;
            public Texture2D Texture;
        }

        /// <summary>Added to the theatre's built things (its StructureSet's meshes, found by name as the others are).</summary>
        public Mesh[] Meshes = new Mesh[0];
        public Binding[] Textures = new Binding[0];

        /// <summary>Where the bundles are, under StreamingAssets; and the one asset in each.</summary>
        public const string Folder = "Theatres", AssetName = "art";
        /// <summary>The same bundles with their textures packed as ASTC, for a phone (Build.cs, PLAN §12.105).</summary>
        public const string AstcFolder = "Theatres-astc";

        /// <summary>Where SceneBuilder keeps a bundle's asset in the project.</summary>
        public static string ProjectPath(string bundle) => $"Assets/_Project/Art/Theatres/{bundle}.asset";
    }
}
