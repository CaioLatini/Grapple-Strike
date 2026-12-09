using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Lighting / atmosphere settings for a map scene.</summary>
    public struct MapEnv
    {
        public Vector3 sunEuler;
        public Color sunColor;
        public float sunIntensity;
        public Color ambSky, ambEquator, ambGround;
        public Color fog;
        public float fogDensity;
        public Color skyTint, skyGround;
        /// <summary>Cloud cover of the sky (0 clear .. 1 overcast); stars show when the sun is weak (night).</summary>
        public float clouds;
        public bool solidSky;
        public Color solidColor;
        public float killY;
        /// <summary>A sea around the map: under its surface (waterLevel) the camera sees murky water of this color.</summary>
        public bool hasWater;
        public float waterLevel;
        public Color underwater;
        public Vector3 camPos, camLook;
        /// <summary>Lobby flyover: an ellipse (radii X/Z, height above flyCenter) around flyCenter. Zero = orbit through
        /// camPos. Closed maps (walls, roofs) fly inside, above the walls or under the roof, so the map can be seen.</summary>
        public Vector3 flyCenter;
        public float flyRX, flyRZ, flyHeight;
        /// <summary>Map cover (grid picture). Zero = same view as camPos/camLook.</summary>
        public Vector3 thumbPos, thumbLook;
    }
}
