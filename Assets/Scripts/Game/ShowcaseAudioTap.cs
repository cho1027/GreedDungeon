using System.IO;
using System.Text;
using UnityEngine;

/// <summary>AudioListener 에 붙어 최종으로 나가는 소리를 16비트로 받아 적는다 (ShowcaseRecorder 가 붙인다)</summary>
public class ShowcaseAudioTap : MonoBehaviour
{
    private readonly MemoryStream _pcm = new MemoryStream();
    private readonly object _lock = new object();
    private volatile bool _on;
    private int _channels = 2;
    private int _rate;

    public void Begin()
    {
        lock (_lock) { _pcm.SetLength(0); }
        _rate = AudioSettings.outputSampleRate;
        _on = true;
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        if (!_on) return;
        _channels = channels;
        var bytes = new byte[data.Length * 2];
        for (int i = 0; i < data.Length; i++)
        {
            short s = (short)(Mathf.Clamp(data[i], -1f, 1f) * 32767f);
            bytes[i * 2] = (byte)(s & 0xff);
            bytes[i * 2 + 1] = (byte)((s >> 8) & 0xff);
        }
        lock (_lock) { _pcm.Write(bytes, 0, bytes.Length); }
    }

    public void EndAndSave(string path)
    {
        _on = false;
        byte[] pcm;
        lock (_lock) { pcm = _pcm.ToArray(); _pcm.SetLength(0); }
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var w = new BinaryWriter(fs))
        {
            int byteRate = _rate * _channels * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + pcm.Length);
            w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt "));
            w.Write(16);
            w.Write((short)1);
            w.Write((short)_channels);
            w.Write(_rate);
            w.Write(byteRate);
            w.Write((short)(_channels * 2));
            w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(pcm.Length);
            w.Write(pcm);
        }
    }
}
