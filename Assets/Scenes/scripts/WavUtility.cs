using System;
using System.IO;
using UnityEngine;

public static class WavUtility
{
    public static byte[] FromAudioClip(AudioClip clip)
    {
        using (MemoryStream memoryStream = new MemoryStream())
        {
            WriteWavHeader(memoryStream, clip);

            float[] samples = new float[clip.samples * clip.channels];
            clip.GetData(samples, 0);

            foreach (var sample in samples)
            {
                short intSample = (short)(sample * 32767);
                byte[] byteArr = BitConverter.GetBytes(intSample);
                memoryStream.Write(byteArr, 0, byteArr.Length);
            }

            return memoryStream.ToArray();
        }
    }

    private static void WriteWavHeader(MemoryStream stream, AudioClip clip)
    {
        int sampleCount = clip.samples * clip.channels;
        int fileSize = 36 + sampleCount * 2;

        stream.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"), 0, 4);
        stream.Write(BitConverter.GetBytes(fileSize), 0, 4);
        stream.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"), 0, 4);

        stream.Write(System.Text.Encoding.ASCII.GetBytes("fmt "), 0, 4);
        stream.Write(BitConverter.GetBytes(16), 0, 4);
        stream.Write(BitConverter.GetBytes((ushort)1), 0, 2);
        stream.Write(BitConverter.GetBytes((ushort)clip.channels), 0, 2);
        stream.Write(BitConverter.GetBytes(clip.frequency), 0, 4);
        stream.Write(BitConverter.GetBytes(clip.frequency * clip.channels * 2), 0, 4);
        stream.Write(BitConverter.GetBytes((ushort)(clip.channels * 2)), 0, 2);
        stream.Write(BitConverter.GetBytes((ushort)16), 0, 2);

        stream.Write(System.Text.Encoding.ASCII.GetBytes("data"), 0, 4);
        stream.Write(BitConverter.GetBytes(sampleCount * 2), 0, 4);
    }

    public static bool Save(string path, AudioClip clip)
    {
        if (clip == null) return false;
        byte[] wavData = FromAudioClip(clip);
        if (wavData == null) return false;
        try
        {
            File.WriteAllBytes(path, wavData);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static AudioClip ToAudioClip(byte[] wavData)
    {
        if (wavData == null || wavData.Length == 0) return null;

        using (MemoryStream stream = new MemoryStream(wavData))
        using (BinaryReader reader = new BinaryReader(stream))
        {
            if (System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4)) != "RIFF") return null;
            reader.ReadInt32();
            if (System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4)) != "WAVE") return null;

            int channels = 1;
            int sampleRate = 24000;
            ushort bitsPerSample = 16;
            int dataSize = 0;
            byte[] data = null;

            while (reader.BaseStream.Position < reader.BaseStream.Length - 8)
            {
                string chunkId = System.Text.Encoding.ASCII.GetString(reader.ReadBytes(4));
                int chunkSize = reader.ReadInt32();

                if (chunkId == "fmt ")
                {
                    ushort audioFormat = reader.ReadUInt16();
                    channels = reader.ReadUInt16();
                    sampleRate = reader.ReadInt32();
                    reader.ReadInt32(); // byteRate
                    reader.ReadUInt16(); // blockAlign
                    bitsPerSample = reader.ReadUInt16();

                    if (chunkSize > 16)
                    {
                        reader.BaseStream.Position += (chunkSize - 16);
                    }
                }
                else if (chunkId == "data")
                {
                    dataSize = chunkSize;
                    if (dataSize <= 0) dataSize = (int)(reader.BaseStream.Length - reader.BaseStream.Position);
                    data = reader.ReadBytes(dataSize);
                    break;
                }
                else
                {
                    if (chunkSize > 0) reader.BaseStream.Position += chunkSize;
                }
            }

            if (data == null) return null;

            float[] audioData = new float[dataSize / 2];
            for (int i = 0; i < audioData.Length; i++)
            {
                audioData[i] = BitConverter.ToInt16(data, i * 2) / 32768f;
            }

            AudioClip audioClip = AudioClip.Create("AudioClip", audioData.Length, channels, sampleRate, false);
            audioClip.SetData(audioData, 0);

            return audioClip;
        }
    }

    public static AudioClip CreateAudioClipFromPCM(byte[] pcmData, int sampleRate = 24000, int channels = 1)
    {
        if (pcmData == null || pcmData.Length == 0) return null;
        if (pcmData.Length % 2 != 0) return null;

        int totalSamples = pcmData.Length / 2;
        float[] audioData = new float[totalSamples];
        for (int i = 0; i < totalSamples; i++)
        {
            short sample = BitConverter.ToInt16(pcmData, i * 2);
            audioData[i] = sample / 32768f;
        }

        AudioClip audioClip = AudioClip.Create("PCMClip", totalSamples / channels, channels, sampleRate, false);
        audioClip.SetData(audioData, 0);
        return audioClip;
    }
}