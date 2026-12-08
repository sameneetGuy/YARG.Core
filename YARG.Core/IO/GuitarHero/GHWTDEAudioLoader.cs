using System;
using System.Collections.Generic;
using System.IO;
using YARG.Core.Audio;

namespace YARG.Core.IO.GuitarHero
{
    internal static class GHWTDEAudioLoader
    {
        private static readonly SongStem[] DRUM_STEMS =
        {
            SongStem.Drums1,
            SongStem.Drums2,
            SongStem.Drums3,
            SongStem.Drums4
        };

        private static readonly SongStem[] INSTRUMENT_STEMS =
        {
            SongStem.Guitar,
            SongStem.Bass,
            SongStem.Vocals
        };

        private static readonly SongStem[] BACKING_STEMS =
        {
            SongStem.Song,
            SongStem.Crowd
        };

        private static readonly SongStem[] PREVIEW_STEMS =
        {
            SongStem.Preview
        };

        internal sealed class AudioSource
        {
            public GHFsbReader Reader { get; }
            public int StreamIndex { get; }
            public SongStem Stem { get; }

            public double Duration =>
                Reader.Sample.Duration;

            public AudioSource(
                GHFsbReader reader,
                int streamIndex,
                SongStem stem)
            {
                Reader = reader;
                StreamIndex = streamIndex;
                Stem = stem;
            }

            public Stream Open()
            {
                return Reader.OpenAudioStream(
                    StreamIndex);
            }
        }

        public static IReadOnlyList<AudioSource>
            DiscoverAudio(string songDirectory)
        {
            string musicDirectory = Path.Combine(
                songDirectory, "Content", "MUSIC");

            var sources = new List<AudioSource>();

            AddContainer(
                sources,
                musicDirectory,
                "_1.fsb.xen",
                DRUM_STEMS);

            AddContainer(
                sources,
                musicDirectory,
                "_2.fsb.xen",
                INSTRUMENT_STEMS);

            AddContainer(
                sources,
                musicDirectory,
                "_3.fsb.xen",
                BACKING_STEMS);

            return sources;
        }

        public static AudioSource? DiscoverPreview(
            string songDirectory)
        {
            string musicDirectory = Path.Combine(
                songDirectory, "Content", "MUSIC");

            var sources = new List<AudioSource>();

            AddContainer(
                sources,
                musicDirectory,
                "_preview.fsb.xen",
                PREVIEW_STEMS,
                required: false);

            return sources.Count == 0
                ? null
                : sources[0];
        }

        public static double GetDuration(
            string songDirectory)
        {
            double duration = 0;

            foreach (var source in
                DiscoverAudio(songDirectory))
            {
                duration = Math.Max(
                    duration, source.Duration);
            }

            return duration;
        }

		public static StemMixer? LoadAudio(
			string songDirectory,
			float speed,
			double volume,
			params SongStem[] ignoreStems)
		{
			var sources = DiscoverAudio(songDirectory);

			var ignored = new HashSet<SongStem>(ignoreStems);

			string songName = Path.GetFileName(songDirectory);

			var mixer = GlobalAudioHandler.CreateMixer(
				songName,
				speed,
				volume,
				clampStemVolume: true,
				normalize: false);

			if (mixer == null)
			{
				return null;
			}

			bool completed = false;

			try
			{
				int addedChannels = 0;

				foreach (var source in sources)
				{
					if (ignored.Contains(source.Stem))
					{
						continue;
					}

					Stream stream = source.Open();

					bool added = false;

					try
					{
						added = mixer.AddChannel(
							stream,
							source.Stem);

						if (!added)
						{
							return null;
						}

						addedChannels++;
					}
					finally
					{
						if (!added)
						{
							stream.Dispose();
						}
					}
				}

				if (addedChannels == 0)
				{
					return null;
				}

				completed = true;

				return mixer;
			}
			finally
			{
				if (!completed)
				{
					mixer.Dispose();
				}
			}
		}

		public static StemMixer? LoadPreviewAudio(
			string songDirectory,
			float speed)
		{
			var preview = DiscoverPreview(songDirectory);

			if (preview == null)
			{
				return LoadAudio(
					songDirectory,
					speed,
					0,
					SongStem.Crowd);
			}

			string songName = Path.GetFileName(songDirectory);

			var mixer = GlobalAudioHandler.CreateMixer(
				songName + "_preview",
				speed,
				0,
				clampStemVolume: false,
				normalize: false);

			if (mixer == null)
			{
				return null;
			}

			bool completed = false;

			try
			{
				Stream stream = preview.Open();

				bool added = false;

				try
				{
					added = mixer.AddChannel(
						stream,
						SongStem.Preview);

					if (!added)
					{
						return null;
					}
				}
				finally
				{
					if (!added)
					{
						stream.Dispose();
					}
				}

				completed = true;

				return mixer;
			}
			finally
			{
				if (!completed)
				{
					mixer.Dispose();
				}
			}
		}

        private static void AddContainer(
            List<AudioSource> sources,
            string musicDirectory,
            string suffix,
            SongStem[] mapping,
            bool required = true)
        {
            string? path = FindContainer(
                musicDirectory, suffix);

            if (path == null)
            {
                if (required)
                {
                    throw new FileNotFoundException(
                        $"Required FSB container " +
                        $"not found: {suffix}");
                }

                return;
            }

            var reader = GHFsbReader.Open(path);

            if (reader.Sample.StreamCount !=
                mapping.Length)
            {
                throw new NotSupportedException(
                    $"Unexpected stream count in " +
                    $"{Path.GetFileName(path)}. " +
                    $"Expected {mapping.Length}, " +
                    $"found {reader.Sample.StreamCount}.");
            }

            for (int i = 0; i < mapping.Length; i++)
            {
                sources.Add(new AudioSource(
                    reader,
                    i,
                    mapping[i]));
            }
        }

        private static string? FindContainer(
            string musicDirectory,
            string suffix)
        {
            string? match = null;

            foreach (string path in
                Directory.EnumerateFiles(musicDirectory))
            {
                if (!Path.GetFileName(path).EndsWith(
                    suffix,
                    StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (match != null)
                {
                    throw new InvalidDataException(
                        $"Multiple FSB containers " +
                        $"match suffix {suffix}.");
                }

                match = path;
            }

            return match;
        }
    }
}
