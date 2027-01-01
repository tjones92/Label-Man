using Godot;
using System;
using System.Collections.Generic;

/// <summary>Recorded office cues with procedural fallbacks for missing samples.</summary>
public static class OfficeFoley {
	private const int Rate = 32000;
	private static readonly Dictionary<string, AudioStreamWav> Cache = new();
	private static readonly HashSet<string> SampleKeys = new(StringComparer.Ordinal) {
		"ashtray", "calendar", "card", "clock", "dial", "door", "drawer-close", "drawer-open",
		"folder", "knock", "match", "paper", "receiver", "ring"
	};
	private static readonly Random Variation = new(1960); // Never advance the simulation's random stream.

	public static AudioStreamPlayer Play(Node host, string sound, float volumeDb = -4f) {
		if (!GodotObject.IsInstanceValid(host) || !host.IsInsideTree() || DisplayServer.GetName() == "headless") return null;
		var player = new AudioStreamPlayer {
			Stream = Get(sound), VolumeDb = volumeDb,
			PitchScale = sound == "ring" ? 1 : .97f + .06f * Variation.NextSingle()
		};
		host.AddChild(player);
		player.Finished += player.QueueFree;
		player.Play();
		return player;
	}

	internal static AudioStreamWav LoadSample(string key) {
		string path = $"res://UI/Office/foley/{key}.wav";
		return ResourceLoader.Exists(path) ? GD.Load<AudioStreamWav>(path) : null;
	}

	internal static AudioStreamWav Get(string key) {
		if (Cache.TryGetValue(key, out var stream)) return stream;
		if (SampleKeys.Contains(key) && LoadSample(key) is { } sample)
			return Cache[key] = sample;
		var s = new Sound(key == "ring" ? 2.12f : 1.25f);
		switch (key) {
			case "knock":
				s.Wood(0, .85f, 154);
				s.Tone(.003f, 441, .034f, .24f);
				s.Rub(0, .022f, .57f, .16f, .75f);
				break;
			case "door":
				s.Click(0, .65f);
				s.Wood(.061f, .53f, 102);
				s.Rub(.07f, .62f, .62f, .008f, .12f);
				for (int i = 0; i < 38; i++) {
					float p = i / 38f;
					s.Tone(.09f + .43f*p + .17f*p*p, 279 + 81*MathF.Sin(4*p), .024f, .08f*MathF.Sin(MathF.PI*p));
				}
				s.Click(.69f, .34f);
				break;
			case "ring":
				// Alternating bell cups. The previous strike still rings as the clapper crosses over.
				for (int i = 0; i < 36; i++) {
					float t = .051f*i, f = i % 2 == 0 ? 936 : 1172;
					float g = .23f + .03f*MathF.Cos(2.2f*i);
					s.Tone(t, f, .071f, g);
					s.Tone(t, f*2.416f, .047f, .63f*g);
					s.Tone(t, f*3.81f, .021f, .37f*g);
					s.Rub(t, .013f, .17f, .24f, .82f);
				}
				break;
			case "receiver":
				s.Wood(0, .39f, 204);
				s.Click(.026f, .7f);
				s.Click(.064f, .44f);
				s.Tone(.052f, 1030, .054f, .064f);
				s.Rub(.05f, .19f, .17f, .05f, .32f);
				break;
			case "dial":
				s.Rub(0, .24f, .29f, .05f, .46f);
				s.Click(.205f, .63f);
				s.Rub(.223f, .51f, .21f, .04f, .29f);
				for (int i = 0; i < 6; i++) {
					s.Click(.24f+i*.082f, .32f);
					s.Click(.27f+i*.082f, .17f);
				}
				s.Wood(.749f, .29f, 239);
				break;
			case "drawer-open":
			case "drawer-close":
				bool opening = key == "drawer-open";
				s.Click(.002f, .31f);
				s.Rub(.01f, .46f, .83f, .009f, .12f);
				for (int i = 0; i < 14; i++) s.Wood(.02f+i*.027f, .036f, 112+i*2);
				s.Wood(.443f, opening ? .38f : .72f, opening ? 143 : 94);
				s.Click(.471f, .28f);
				break;
			case "ashtray":
				// Fingernail and glass, then the short scrape of a heavy base on wood.
				s.Rub(0, .07f, .31f, .025f, .35f);
				s.Wood(.048f, .23f, 203);
				s.Tone(.054f, 1512, .073f, .16f);
				s.Tone(.054f, 2625, .044f, .10f);
				s.Tone(.054f, 4281, .026f, .06f);
				break;
			case "clock":
				s.Click(0, .44f);
				s.Click(.117f, .32f);
				s.Tone(.117f, 1877, .035f, .06f);
				break;
			case "folder":
				s.Rub(0, .29f, .52f, .012f, .26f);
				s.Leaf(.04f, .68f);
				s.Wood(.249f, .39f, 126);
				break;
			case "calendar":
				s.Leaf(0, .66f);
				s.Tone(.078f, 2150, .052f, .065f);
				s.Click(.128f, .26f);
				break;
			case "card":
				s.Rub(0, .102f, .44f, .13f, .68f);
				s.Click(.069f, .32f);
				s.Wood(.079f, .17f, 354);
				break;
			case "match":
				// A kitchen match: the scrape, the flare, then the flame settling.
				s.Rub(0, .16f, .62f, .19f, .88f);
				s.Click(.128f, .24f);
				s.Rub(.12f, .34f, .95f, .035f, .52f);
				s.Rub(.26f, .72f, .34f, .012f, .16f);
				for (int i = 0; i < 9; i++) s.Click(.36f+i*.061f, .05f);
				break;
			case "paper":
				s.Leaf(0, .87f);
				s.Leaf(.108f, .57f);
				s.Rub(.20f, .24f, .22f, .05f, .46f);
				break;
			default: throw new ArgumentException("Unknown office sound", nameof(key));
		}
		return Cache[key] = s.Render();
	}

	private sealed class Sound {
		private readonly float[] samples;
		private readonly Random noise = new(1959);
		public Sound(float seconds) => samples = new float[(int)(Rate*seconds)];

		public void Tone(float at, float hz, float decay, float gain) {
			int start = (int)(at*Rate);
			int count = Math.Min(samples.Length-start, (int)(decay*Rate*7));
			for (int i = 0; i < count; i++) {
				float t = (float)i/Rate;
				samples[start+i] += gain * MathF.Min(1, i/18f) * MathF.Exp(-t/decay) * MathF.Sin(MathF.Tau*hz*t);
			}
		}

		// A band of noise with a soft attack and uneven pressure through the stroke.
		public void Rub(float at, float duration, float gain, float slow, float fast) {
			int start = (int)(at*Rate), count = (int)(duration*Rate);
			float lo = 0, hi = 0;
			for (int i = 0; i < count; i++) {
				float n = noise.NextSingle()*2-1, p = (float)i/count;
				lo += slow*(n-lo);
				hi += fast*(n-hi);
				float envelope = MathF.Sin(MathF.PI*p) * (.76f+.15f*MathF.Sin(29*p)+.09f*MathF.Cos(51*p));
				samples[start+i] += gain * envelope * (hi-lo);
			}
		}

		public void Wood(float at, float gain, float pitch) {
			Tone(at, pitch, .037f, gain*.64f);
			Tone(at, pitch*1.73f, .023f, gain*.34f);
			Tone(at, pitch*3.17f, .014f, gain*.18f);
			Rub(at, .018f, gain*.53f, .02f, .48f);
		}

		public void Click(float at, float gain) {
			Rub(at, .009f, gain, .17f, .95f);
			Tone(at, 764, .008f, gain*.48f);
			Tone(at, 1823, .005f, gain*.29f);
		}

		public void Leaf(float at, float gain) {
			Rub(at, .19f, gain*.47f, .095f, .61f);
			Rub(at+.048f, .20f, gain*.45f, .025f, .29f);
			for (int i = 0; i < 13; i++) {
				float t = at+.016f+noise.NextSingle()*.175f;
				Rub(t, .008f+.028f*noise.NextSingle(), gain*.22f, .24f, .94f);
			}
			Wood(at+.181f, gain*.19f, 251);
		}

		public AudioStreamWav Render() {
			int count = samples.Length;
			while (count > 1 && MathF.Abs(samples[count-1]) < .0001f) count--;
			// Two quiet early reflections from the paneled room. Leave the dry attack intact.
			var data = new byte[(count+1024)*2];
			for (int i = 0; i < count+1024; i++) {
				float x = i < count ? samples[i] : 0;
				if (i >= 419 && i-419 < count) x += .105f*samples[i-419];
				if (i >= 971 && i-971 < count) x -= .063f*samples[i-971];
				short sample = (short)(MathF.Tanh(x)*31000);
				data[i*2] = (byte)sample;
				data[i*2+1] = (byte)(sample >> 8);
			}
			return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Rate, Data = data };
		}
	}
}
