using System;
using System.IO;
using System.Text;

namespace DDS_MusicExpansion.Core
{
    /// <summary>
    /// Fast, zero-decode header parser for MP3, WAV, and OGG Vorbis durations.
    /// Avoids decoding entire audio files through UnityWebRequest just to index track lengths.
    /// </summary>
    internal static class AudioDurationProbe
    {
        private static readonly int[] Mpeg1Layer3Bitrates =
        {
            0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0
        };

        private static readonly int[] Mpeg2Layer3Bitrates =
        {
            0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0
        };

        private static readonly int[] Mpeg1SampleRates = { 44100, 48000, 32000, 0 };
        private static readonly int[] Mpeg2SampleRates = { 22050, 24000, 16000, 0 };
        private static readonly int[] Mpeg25SampleRates = { 11025, 12000, 8000, 0 };

        public static bool TryGetDurationSeconds(string filePath, out float durationSeconds)
        {
            durationSeconds = 0f;
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return false;

            try
            {
                string ext = (Path.GetExtension(filePath) ?? "").ToLowerInvariant();
                switch (ext)
                {
                    case ".mp3":
                        return TryGetMp3Duration(filePath, out durationSeconds);
                    case ".wav":
                        return TryGetWavDuration(filePath, out durationSeconds);
                    case ".ogg":
                        return TryGetOggVorbisDuration(filePath, out durationSeconds);
                    default:
                        return false;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool TryGetWavDuration(string filePath, out float duration)
        {
            duration = 0f;
            using (var fs = File.OpenRead(filePath))
            using (var br = new BinaryReader(fs))
            {
                if (fs.Length < 44) return false;
                if (Encoding.ASCII.GetString(br.ReadBytes(4)) != "RIFF") return false;
                br.ReadUInt32(); // file size
                if (Encoding.ASCII.GetString(br.ReadBytes(4)) != "WAVE") return false;

                uint byteRate = 0;
                uint dataSize = 0;

                while (fs.Position + 8 <= fs.Length)
                {
                    string chunkId = Encoding.ASCII.GetString(br.ReadBytes(4));
                    uint chunkSize = br.ReadUInt32();

                    if (chunkId == "fmt " && chunkSize >= 16 && fs.Position + chunkSize <= fs.Length)
                    {
                        br.ReadUInt16(); // format
                        br.ReadUInt16(); // channels
                        br.ReadUInt32(); // sampleRate
                        byteRate = br.ReadUInt32();
                        fs.Seek(chunkSize - 12, SeekOrigin.Current);
                    }
                    else if (chunkId == "data")
                    {
                        dataSize = chunkSize;
                        break;
                    }
                    else
                    {
                        long skip = chunkSize + (chunkSize & 1);
                        if (fs.Position + skip > fs.Length) break;
                        fs.Seek(skip, SeekOrigin.Current);
                    }
                }

                if (byteRate > 0 && dataSize > 0)
                {
                    duration = (float)dataSize / byteRate;
                    return duration > 0.05f;
                }
            }
            return false;
        }

        private static bool TryGetMp3Duration(string filePath, out float duration)
        {
            duration = 0f;
            using (var fs = File.OpenRead(filePath))
            {
                long fileLen = fs.Length;
                if (fileLen < 128) return false;

                byte[] header = new byte[10];
                if (fs.Read(header, 0, 10) < 10) return false;

                long audioStart = 0;
                // Skip ID3v2 tag if present
                if (header[0] == 'I' && header[1] == 'D' && header[2] == '3')
                {
                    int tagSize = ((header[6] & 0x7F) << 21) |
                                  ((header[7] & 0x7F) << 14) |
                                  ((header[8] & 0x7F) << 7) |
                                  (header[9] & 0x7F);
                    audioStart = 10 + tagSize;
                    if ((header[5] & 0x10) != 0) audioStart += 10; // footer
                }

                if (audioStart >= fileLen - 4) return false;

                // Check for ID3v1 tag at end of file
                long audioEnd = fileLen;
                if (fileLen > 128)
                {
                    fs.Seek(fileLen - 128, SeekOrigin.Begin);
                    byte[] tail = new byte[3];
                    if (fs.Read(tail, 0, 3) == 3 && tail[0] == 'T' && tail[1] == 'A' && tail[2] == 'G')
                    {
                        audioEnd -= 128;
                    }
                }

                // Read up to 64 KB from audioStart to locate first valid MPEG frame header
                fs.Seek(audioStart, SeekOrigin.Begin);
                int readLen = (int)Math.Min(65536, audioEnd - audioStart);
                byte[] buf = new byte[readLen];
                readLen = fs.Read(buf, 0, readLen);

                for (int i = 0; i <= readLen - 4; i++)
                {
                    if (buf[i] != 0xFF || (buf[i + 1] & 0xE0) != 0xE0) continue;

                    int versionBits = (buf[i + 1] >> 3) & 0x03; // 0=2.5, 1=reserved, 2=2, 3=1
                    int layerBits = (buf[i + 1] >> 1) & 0x03;   // 1=Layer III
                    int bitrateIdx = (buf[i + 2] >> 4) & 0x0F;
                    int sampleRateIdx = (buf[i + 2] >> 2) & 0x03;
                    int channelMode = (buf[i + 3] >> 6) & 0x03;

                    if (versionBits == 1 || layerBits != 1 || bitrateIdx == 0 || bitrateIdx == 15 || sampleRateIdx == 3)
                        continue;

                    int sampleRate = versionBits == 3 ? Mpeg1SampleRates[sampleRateIdx]
                                   : versionBits == 2 ? Mpeg2SampleRates[sampleRateIdx]
                                   : Mpeg25SampleRates[sampleRateIdx];
                    int bitrateKbps = versionBits == 3 ? Mpeg1Layer3Bitrates[bitrateIdx]
                                    : Mpeg2Layer3Bitrates[bitrateIdx];

                    if (sampleRate <= 0 || bitrateKbps <= 0) continue;

                    int samplesPerFrame = versionBits == 3 ? 1152 : 576;

                    // Check for Xing / Info VBR header inside this first frame
                    int sideInfoSize = versionBits == 3
                        ? (channelMode == 3 ? 17 : 32)
                        : (channelMode == 3 ? 9 : 17);
                    int xingOffset = i + 4 + sideInfoSize;

                    if (xingOffset + 12 <= readLen &&
                        ((buf[xingOffset] == 'X' && buf[xingOffset + 1] == 'i' && buf[xingOffset + 2] == 'n' && buf[xingOffset + 3] == 'g') ||
                         (buf[xingOffset] == 'I' && buf[xingOffset + 1] == 'n' && buf[xingOffset + 2] == 'f' && buf[xingOffset + 3] == 'o')))
                    {
                        uint flags = ((uint)buf[xingOffset + 4] << 24) |
                                     ((uint)buf[xingOffset + 5] << 16) |
                                     ((uint)buf[xingOffset + 6] << 8) |
                                     buf[xingOffset + 7];
                        if ((flags & 0x01) != 0)
                        {
                            uint frames = ((uint)buf[xingOffset + 8] << 24) |
                                          ((uint)buf[xingOffset + 9] << 16) |
                                          ((uint)buf[xingOffset + 10] << 8) |
                                          buf[xingOffset + 11];
                            if (frames > 0)
                            {
                                duration = (float)((double)frames * samplesPerFrame / sampleRate);
                                return duration > 0.05f;
                            }
                        }
                    }

                    // Check for VBRI header (at offset +36 from frame start)
                    int vbriOffset = i + 36;
                    if (vbriOffset + 18 <= readLen &&
                        buf[vbriOffset] == 'V' && buf[vbriOffset + 1] == 'B' &&
                        buf[vbriOffset + 2] == 'R' && buf[vbriOffset + 3] == 'I')
                    {
                        uint frames = ((uint)buf[vbriOffset + 14] << 24) |
                                      ((uint)buf[vbriOffset + 15] << 16) |
                                      ((uint)buf[vbriOffset + 16] << 8) |
                                      buf[vbriOffset + 17];
                        if (frames > 0)
                        {
                            duration = (float)((double)frames * samplesPerFrame / sampleRate);
                            return duration > 0.05f;
                        }
                    }

                    // CBR fallback
                    long audioBytes = audioEnd - (audioStart + i);
                    if (audioBytes > 0)
                    {
                        duration = (float)(audioBytes * 8.0 / (bitrateKbps * 1000.0));
                        return duration > 0.05f;
                    }
                }
            }
            return false;
        }

        private static bool TryGetOggVorbisDuration(string filePath, out float duration)
        {
            duration = 0f;
            using (var fs = File.OpenRead(filePath))
            {
                long fileLen = fs.Length;
                if (fileLen < 64) return false;

                // Read first 4 KB to find Vorbis identification header and sample rate
                int headLen = (int)Math.Min(4096, fileLen);
                byte[] head = new byte[headLen];
                headLen = fs.Read(head, 0, headLen);

                uint sampleRate = 0;
                for (int i = 0; i <= headLen - 16; i++)
                {
                    if (head[i] == 0x01 &&
                        head[i + 1] == 'v' && head[i + 2] == 'o' && head[i + 3] == 'r' &&
                        head[i + 4] == 'b' && head[i + 5] == 'i' && head[i + 6] == 's')
                    {
                        sampleRate = BitConverter.ToUInt32(head, i + 12);
                        break;
                    }
                }

                if (sampleRate == 0) return false;

                // Search last 64 KB for the final OggS page granule position
                int tailLen = (int)Math.Min(65536, fileLen);
                fs.Seek(fileLen - tailLen, SeekOrigin.Begin);
                byte[] tail = new byte[tailLen];
                tailLen = fs.Read(tail, 0, tailLen);

                for (int i = tailLen - 14; i >= 0; i--)
                {
                    if (tail[i] == 'O' && tail[i + 1] == 'g' && tail[i + 2] == 'g' && tail[i + 3] == 'S')
                    {
                        long granule = BitConverter.ToInt64(tail, i + 6);
                        if (granule > 0)
                        {
                            duration = (float)((double)granule / sampleRate);
                            return duration > 0.05f;
                        }
                    }
                }
            }
            return false;
        }
    }
}
