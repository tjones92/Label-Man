using System;
using Godot;

/// <summary>
/// Packs a finished portrait as DXT5, a quarter of its plain size, which the graphics card reads directly. Godot's own
/// Image.Compress is only in the editor: exported games refuse it. Safe to call off the main thread.
/// </summary>
public static class PortraitPacker {
	private const int Block = 4, BlockBytes = 16;

	/// <summary>Takes RGBA8 with mipmaps and returns the same picture in DXT5 with mipmaps.</summary>
	public static Image Pack(Image image) {
		int width = image.GetWidth(), height = image.GetHeight(), levels = image.GetMipmapCount() + 1, bytes = 0;
		// Every level is rounded up to whole blocks.
		for (int level = 0; level < levels; level++)
			bytes += (Math.Max(1, width >> level) + 3) / Block * ((Math.Max(1, height >> level) + 3) / Block) * BlockBytes;
		byte[] source = image.GetData(), packed = new byte[bytes];
		int at = 0;
		Span<int> texels = stackalloc int[64];
		for (int level = 0; level < levels; level++) {
			int start = (int)image.GetMipmapOffset(level);
			int w = Math.Max(1, width >> level), h = Math.Max(1, height >> level);
			for (int y = 0; y < h; y += Block) for (int x = 0; x < w; x += Block) {
				for (int i = 0; i < 16; i++) {
					int from = start + (Math.Min(y + i / 4, h - 1) * w + Math.Min(x + i % 4, w - 1)) * 4;
					for (int c = 0; c < 4; c++) texels[i * 4 + c] = source[from + c];
				}
				PackAlpha(texels, packed.AsSpan(at, 8));
				PackColor(texels, packed.AsSpan(at + 8, 8));
				at += BlockBytes;
			}
		}
		return Image.CreateFromData(width, height, levels > 1, Image.Format.Dxt5, packed);
	}

	private static void PackAlpha(ReadOnlySpan<int> texels, Span<byte> to) {
		int low = 255, high = 0;
		for (int i = 3; i < 64; i += 4) { low = Math.Min(low, texels[i]); high = Math.Max(high, texels[i]); }
		to[0] = (byte)high;
		to[1] = (byte)low;
		ulong picks = 0;
		if (high > low)
			for (int i = 0; i < 16; i++) {
				// Seven even steps from high to low; the format numbers the ends 0 and 1 and the steps between 2 to 7.
				int step = ((high - texels[i * 4 + 3]) * 7 + (high - low) / 2) / (high - low);
				picks |= (ulong)(step == 0 ? 0 : step == 7 ? 1 : step + 1) << (3 * i);
			}
		for (int i = 0; i < 6; i++) to[2 + i] = (byte)(picks >> (8 * i));
	}

	private static void PackColor(ReadOnlySpan<int> texels, Span<byte> to) {
		float r = 0, g = 0, b = 0;
		for (int i = 0; i < 64; i += 4) { r += texels[i]; g += texels[i + 1]; b += texels[i + 2]; }
		var mean = new Vector3(r, g, b) / 16f;
		float rr = 0, gg = 0, bb = 0, rg = 0, rb = 0, gb = 0;
		for (int i = 0; i < 64; i += 4) {
			float x = texels[i] - mean.X, y = texels[i + 1] - mean.Y, z = texels[i + 2] - mean.Z;
			rr += x * x; gg += y * y; bb += z * z; rg += x * y; rb += x * z; gb += y * z;
		}
		// The line through color space that the block's texels lie along.
		var axis = new Vector3(rr, gg, bb) + new Vector3(rg + rb, rg + gb, rb + gb) + new Vector3(0.01f, 0.02f, 0.01f);
		for (int i = 0; i < 4; i++) {
			axis = new Vector3(rr * axis.X + rg * axis.Y + rb * axis.Z, rg * axis.X + gg * axis.Y + gb * axis.Z, rb * axis.X + gb * axis.Y + bb * axis.Z);
			float size = Math.Max(Math.Abs(axis.X), Math.Max(Math.Abs(axis.Y), Math.Abs(axis.Z)));
			if (size < 1e-6f) { axis = Vector3.One; break; }
			axis /= size;
		}
		axis = axis.Normalized();
		float near = float.MaxValue, far = float.MinValue;
		for (int i = 0; i < 64; i += 4) {
			float along = (new Vector3(texels[i], texels[i + 1], texels[i + 2]) - mean).Dot(axis);
			near = Math.Min(near, along);
			far = Math.Max(far, along);
		}
		Vector3 first = mean + axis * far, second = mean + axis * near;
		uint picks = Choose(texels, To565(first), To565(second), out int error);
		int a = To565(first), z0 = To565(second);
		// Moving the ends to suit the picks usually helps once.
		if (error > 0 && Refit(texels, picks, out first, out second)) {
			int a2 = To565(first), z2 = To565(second);
			uint again = Choose(texels, a2, z2, out int better);
			if (better < error) { a = a2; z0 = z2; picks = again; }
		}
		// Keep the larger end first, for hardware that reads the order as a mode. Swapping ends flips each pick's low bit.
		if (a < z0) { (a, z0) = (z0, a); picks ^= 0x55555555u; }
		to[0] = (byte)a; to[1] = (byte)(a >> 8);
		to[2] = (byte)z0; to[3] = (byte)(z0 >> 8);
		for (int i = 0; i < 4; i++) to[4 + i] = (byte)(picks >> (8 * i));
	}

	/// <summary>The nearest of the four colors for every texel, two bits each: the ends are 0 and 1, the thirds 2 and 3.</summary>
	private static uint Choose(ReadOnlySpan<int> texels, int a, int z, out int error) {
		Span<int> palette = stackalloc int[12];
		From565(a, palette);
		From565(z, palette[3..]);
		for (int c = 0; c < 3; c++) {
			palette[6 + c] = (2 * palette[c] + palette[3 + c]) / 3;
			palette[9 + c] = (palette[c] + 2 * palette[3 + c]) / 3;
		}
		uint picks = 0;
		error = 0;
		for (int i = 0; i < 16; i++) {
			int best = int.MaxValue, pick = 0;
			for (int p = 0; p < 4; p++) {
				int r = texels[i * 4] - palette[p * 3], g = texels[i * 4 + 1] - palette[p * 3 + 1], b = texels[i * 4 + 2] - palette[p * 3 + 2];
				int miss = r * r + g * g + b * b;
				if (miss < best) { best = miss; pick = p; }
			}
			picks |= (uint)pick << (2 * i);
			error += best;
		}
		return picks;
	}

	/// <summary>The two ends that fit the texels best, by least squares, with every pick held.</summary>
	private static bool Refit(ReadOnlySpan<int> texels, uint picks, out Vector3 first, out Vector3 second) {
		float aa = 0, zz = 0, az = 0;
		Vector3 sumA = Vector3.Zero, sumZ = Vector3.Zero;
		for (int i = 0; i < 16; i++) {
			float share = ((picks >> (2 * i)) & 3) switch { 0 => 1f, 1 => 0f, 2 => 2f / 3f, _ => 1f / 3f };
			var color = new Vector3(texels[i * 4], texels[i * 4 + 1], texels[i * 4 + 2]);
			aa += share * share; zz += (1f - share) * (1f - share); az += share * (1f - share);
			sumA += color * share;
			sumZ += color * (1f - share);
		}
		float scale = aa * zz - az * az;
		first = second = Vector3.Zero;
		if (Math.Abs(scale) < 1e-4f) return false;
		first = (sumA * zz - sumZ * az) / scale;
		second = (sumZ * aa - sumA * az) / scale;
		return true;
	}

	private static int To565(Vector3 color) =>
		Math.Clamp((int)(color.X * 31f / 255f + 0.5f), 0, 31) << 11 | Math.Clamp((int)(color.Y * 63f / 255f + 0.5f), 0, 63) << 5 | Math.Clamp((int)(color.Z * 31f / 255f + 0.5f), 0, 31);

	private static void From565(int packed, Span<int> to) {
		int r = packed >> 11, g = packed >> 5 & 63, b = packed & 31;
		to[0] = r << 3 | r >> 2;
		to[1] = g << 2 | g >> 4;
		to[2] = b << 3 | b >> 2;
	}
}
