using UnityEngine;

namespace LumiWorld.Acs
{
    public enum SkyMoment { Sunrise, Daylight, GoldenHour, Sunset, BlueHour, Moonlight }

    // Art keys in sRGB. Durations are fractions of the two gameplay phases.
    internal struct WorldLightingPalette
    {
        public Color sun, sky, equator, ground, cloud, deep, shallow, reflection;
        public float intensity, pitch, yaw, lamps, dusk;

        private static Color RGB(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        private WorldLightingPalette(int sun, int sky, int equator, int ground, int cloud,
            int deep, int shallow, int reflection, float intensity, float pitch, float yaw, float lamps, float dusk)
        {
            this.sun = RGB(sun);
            this.sky = RGB(sky);
            this.equator = RGB(equator);
            this.ground = RGB(ground);
            this.cloud = RGB(cloud);
            this.deep = RGB(deep);
            this.shallow = RGB(shallow);
            this.reflection = RGB(reflection);
            this.intensity = intensity;
            this.pitch = pitch;
            this.yaw = yaw;
            this.lamps = lamps;
            this.dusk = dusk;
        }

        private static readonly WorldLightingPalette[] Keys =
        {
            // Key, ambient gradient, cloud, sea, shelf, glint, strength, elevation, heading, lamps, warm sky.
            new WorldLightingPalette(0xffd39d,0xc0b9de,0xd9b5a9,0x768e9c,0xffded6,0x477da0,0x78b4b6,0xffbc8e, .96f,22,104,.22f,.79f),
            new WorldLightingPalette(0xffecd1,0x94bbe5,0xa8b8c4,0x669693,0xffffff,0x017fac,0x50b4ad,0xe2fbff, 1,51,185,0,0),
            new WorldLightingPalette(0xffb044,0x9eaad0,0xcaa785,0x778f8b,0xffe2af,0x3d7289,0x669691,0xffa02b, 1.21f,29,181,.08f,.72f),
            new WorldLightingPalette(0xff9563,0xb095be,0xd7968d,0x787e9b,0xffb8af,0x405e91,0x7994a8,0xff9665, .93f,18,176,.58f,1),
            new WorldLightingPalette(0xc2bbff,0x888fd8,0x928ea8,0x52668a,0xb1b6e2,0x25528e,0x428ba8,0xffb3cb, .83f,29,165,.88f,.33f),
            new WorldLightingPalette(0xabbeff,0x708dc9,0x717ea1,0x456884,0x879bce,0x0e4d84,0x29879b,0xd2ddff, .80f,37,181,1,0)
        };

        public static WorldLightingPalette Key(SkyMoment moment) => Keys[(int)moment];

        public static SkyMoment Moment(bool night, float progress)
        {
            float seconds = progress * 210f;
            if (night) return seconds < 20 ? SkyMoment.BlueHour : SkyMoment.Moonlight;
            if (seconds < 20) return SkyMoment.Sunrise;
            if (seconds < 165) return SkyMoment.Daylight;
            return seconds < 195 ? SkyMoment.GoldenHour : SkyMoment.Sunset;
        }

        public static WorldLightingPalette Sample(bool night, float progress)
        {
            float s = progress * 210;
            if (night) return Fade(4, 5, 5, 23, s);
            if (s < 135) return Fade(0, 1, 5, 23, s);
            if (s < 180) return Fade(1, 2, 145, 177, s);
            return Fade(2, 3, 180, 202, s);
        }

        private static WorldLightingPalette Fade(int a, int b, float from, float to, float s)
            => Mix(Keys[a], Keys[b], Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, s)));

        public static WorldLightingPalette Mix(WorldLightingPalette a, WorldLightingPalette b, float t)
        {
            return new WorldLightingPalette
            {
                sun = Color.Lerp(a.sun,b.sun,t), sky = Color.Lerp(a.sky,b.sky,t),
                equator = Color.Lerp(a.equator,b.equator,t), ground = Color.Lerp(a.ground,b.ground,t),
                cloud = Color.Lerp(a.cloud,b.cloud,t), deep = Color.Lerp(a.deep,b.deep,t),
                shallow = Color.Lerp(a.shallow,b.shallow,t), reflection = Color.Lerp(a.reflection,b.reflection,t),
                intensity = Mathf.Lerp(a.intensity,b.intensity,t), yaw = Mathf.LerpAngle(a.yaw,b.yaw,t), pitch = Mathf.Lerp(a.pitch,b.pitch,t),
                lamps = Mathf.Lerp(a.lamps,b.lamps,t), dusk = Mathf.Lerp(a.dusk,b.dusk,t)
            };
        }
    }
}
