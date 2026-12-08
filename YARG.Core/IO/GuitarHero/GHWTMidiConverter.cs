using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Melanchall.DryWetMidi.Common;
using Melanchall.DryWetMidi.Core;
using MoonscraperChartEditor.Song.IO;

namespace YARG.Core.IO.GuitarHero
{
    internal static class GHWTMidiConverter
    {
        private const int EXPERT_GREEN = 96;
		private const int EXPERT_OPEN = 95;
		private const int EXPERT_FORCE_HOPO = 101;
		private const int EXPERT_FORCE_STRUM = 102;
		private const int STAR_POWER = 116;

		public static MidiFile Convert(
			GHTempoMap tempoMap,
			GHWTNote[] notes,
			int[][] timeSignatures,
			int[][]? starPowerPhrases = null,
			int[][]? tappingPhrases = null)
		{
			var tempoTrack = CreateTempoTrack(
				tempoMap, timeSignatures);

			var guitarTrack = CreateGuitarTrack(
				tempoMap,
				notes,
				starPowerPhrases ?? Array.Empty<int[]>(),
				tappingPhrases ?? Array.Empty<int[]>());

			var midi = new MidiFile(
				tempoTrack, guitarTrack);

			midi.TimeDivision =
				new TicksPerQuarterNoteTimeDivision(
					checked((short)tempoMap.Resolution));

			return midi;
		}

        private static TrackChunk CreateTempoTrack(
            GHTempoMap tempoMap,
            int[][] timeSignatures)
        {
            var events = new List<(long Tick, MidiEvent Event)>();

            long previousTempo = -1;

            for (int i = 0; i < tempoMap.FretbarCount - 1; i++)
            {
                long tempo = tempoMap.GetTempoMicroseconds(i);

                if (tempo == previousTempo)
                {
                    continue;
                }

                long tick = (long)i * tempoMap.Resolution;

                events.Add((
                    tick,
                    new SetTempoEvent(tempo)));

                previousTempo = tempo;
            }

            foreach (var signature in timeSignatures)
            {
                if (signature.Length != 3)
                {
                    throw new InvalidDataException(
                        "Invalid GH time signature.");
                }

                int time = signature[0];
                int numerator = signature[1];
                int denominator = signature[2];

                if (time < 0 ||
                    numerator <= 0 ||
                    numerator > 255 ||
                    denominator <= 0 ||
                    denominator > 128 ||
                    (denominator & (denominator - 1)) != 0)
                {
                    throw new InvalidDataException(
                        "Invalid time signature values.");
                }

                long tick = tempoMap.MillisecondsToTicks(time);

                events.Add((
                    tick,
                    new TimeSignatureEvent(
                        (byte)numerator,
                        (byte)denominator)));
            }

            return BuildTrack(events);
        }

		private static TrackChunk CreateGuitarTrack(
			GHTempoMap tempoMap,
			GHWTNote[] notes,
			int[][] starPowerPhrases,
			int[][] tappingPhrases)
		{
			var events = new List<(long Tick, MidiEvent Event)>();

			events.Add((
				0,
				new SequenceTrackNameEvent("PART GUITAR")));

			events.Add((
				0,
				new TextEvent(
					$"[{MidIOHelper.ENHANCED_OPENS_TEXT}]")));

			foreach (var note in notes)
			{
				long start = tempoMap.MillisecondsToTicks(
					note.Time);

				long end = tempoMap.MillisecondsToTicks(
					checked(note.Time + note.Duration));

				end = Math.Max(start + 1, end);

				for (int fret = 0; fret < 5; fret++)
				{
					if ((note.FretMask & (1 << fret)) == 0)
					{
						continue;
					}

					AddNote(
						events,
						EXPERT_GREEN + fret,
						start,
						end);
				}

				if (note.Open)
				{
					AddNote(
						events,
						EXPERT_OPEN,
						start,
						end);
				}

				if (note.FretMask != 0)
				{
					int marker = note.IsHopo
						? EXPERT_FORCE_HOPO
						: EXPERT_FORCE_STRUM;

					AddNote(
						events,
						marker,
						start,
						start + 1);
				}
			}

			AddPhraseMarkers(
				events,
				tempoMap,
				starPowerPhrases,
				STAR_POWER);

			AddPhraseMarkers(
				events,
				tempoMap,
				tappingPhrases,
				MidIOHelper.TAP_NOTE_CH);

			return BuildTrack(events);
		}

		private static void AddPhraseMarkers(
			List<(long Tick, MidiEvent Event)> events,
			GHTempoMap tempoMap,
			int[][] phrases,
			int marker)
		{
			foreach (var phrase in phrases)
			{
				if (phrase.Length != 2 &&
					phrase.Length != 3)
				{
					throw new InvalidDataException(
						"Invalid Guitar Hero phrase.");
				}

				int time = phrase[0];
				int duration = phrase[1];

				if (time < 0 || duration < 0)
				{
					throw new InvalidDataException(
						"Invalid Guitar Hero phrase timing.");
				}

				long start = tempoMap.MillisecondsToTicks(time);

				long end = tempoMap.MillisecondsToTicks(
					checked(time + duration));

				end = Math.Max(start + 1, end);

				AddNote(
					events,
					marker,
					start,
					end);
			}
		}

        private static void AddNote(
            List<(long Tick, MidiEvent Event)> events,
            int noteNumber,
            long start,
            long end)
        {
            var pitch = (SevenBitNumber)noteNumber;

            events.Add((
                start,
                new NoteOnEvent(
                    pitch,
                    (SevenBitNumber)100)));

            events.Add((
                end,
                new NoteOffEvent(
                    pitch,
                    (SevenBitNumber)0)));
        }

        private static TrackChunk BuildTrack(
            List<(long Tick, MidiEvent Event)> events)
        {
            var track = new TrackChunk();

            long previousTick = 0;

            foreach (var item in events
                .OrderBy(e => e.Tick)
                .ThenBy(e => e.Event is NoteOffEvent ? 0 : 1))
            {
                item.Event.DeltaTime =
                    item.Tick - previousTick;

                track.Events.Add(item.Event);

                previousTick = item.Tick;
            }

            return track;
        }
    }
}
