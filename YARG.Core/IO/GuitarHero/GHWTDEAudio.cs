#nullable enable

using YARG.Core.Audio;

namespace YARG.Core.IO.GuitarHero
{
    /// <summary>
    /// Provides direct audio loading from Guitar Hero
    /// World Tour Definitive Edition song packages.
    /// </summary>
    public static class GHWTDEAudio
    {
        public static StemMixer? LoadAudio(
            string songDirectory,
            float speed,
            double volume,
            params SongStem[] ignoreStems)
        {
            return GHWTDEAudioLoader.LoadAudio(
                songDirectory,
                speed,
                volume,
                ignoreStems);
        }

        public static StemMixer? LoadPreviewAudio(
            string songDirectory,
            float speed)
        {
            return GHWTDEAudioLoader.LoadPreviewAudio(
                songDirectory,
                speed);
        }
    }
}
