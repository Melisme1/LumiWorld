using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The little island of the splash screen: real terrain and scenery prefabs from the game.
/// Lives at Resources/SplashStage so everything is included in player builds.
/// Edit it in the Inspector, or rebuild the default with LumiWorld > Splash > Rebuild Stage.
/// </summary>
public sealed class SplashStage : ScriptableObject
{
    public const string ResourcePath = "SplashStage";

    [Serializable]
    public sealed class Prop
    {
        public GameObject prefab;
        [Tooltip("Position on the tile, measured from the tile's base.")]
        public Vector3 position;
        public float yaw;
        public float scale = 1f;
    }

    [Serializable]
    public sealed class Piece
    {
        public int q;
        public int r;
        public GameObject tile;
        public List<Prop> props = new List<Prop>();
    }

    [Tooltip("Dropped in this order.")]
    public List<Piece> pieces = new List<Piece>();
    public Material ocean;
}
