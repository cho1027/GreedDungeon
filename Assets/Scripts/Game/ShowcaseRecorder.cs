using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

/// <summary>
/// 시연 모드 녹화기 (외부 프로그램 없이 게임 화면 + 소리를 파일로 남긴다).
///  - ShowcaseDirector 가 녹화를 켜고 끈다 (F7 = 녹화하며 시연)
///  - 저장 위치: Assets/ShowcaseCapture~ (끝의 ~ 때문에 Unity 가 가져오지 않는다)
///      frames_000.bin ...  : JPG 프레임을 이어 붙인 파일 (약 150MB 마다 나뉜다)
///      index.txt           : 프레임마다 "칸번호 파일번호 위치 크기" (칸 = 1/30초)
///      audio.wav           : 게임 소리 (AudioListener 에 들리는 그대로)
///      info.txt            : 해상도, fps, 프레임 수
///  나중에 ffmpeg 로 영상(mp4)으로 합친다.
/// </summary>
public class ShowcaseRecorder : MonoBehaviour
{
    public const int Fps = 30;
    private const int MaxWidth = 1920;
    private const int JpgQuality = 85;
    private const long ChunkBytes = 150L * 1024 * 1024;

    public static string Folder => Path.Combine(Application.dataPath, "ShowcaseCapture~");
    public static bool IsRecording => _instance != null && _instance._recording;

    private static ShowcaseRecorder _instance;

    private bool _recording;
    private double _start;
    private int _lastSlot = -1;
    private int _frames;
    private int _width, _height;
    private RenderTexture _full, _small;
    private ShowcaseAudioTap _tap;

    // 인코딩·쓰기는 다른 스레드에서
    private readonly ConcurrentQueue<Job> _queue = new ConcurrentQueue<Job>();
    private readonly AutoResetEvent _signal = new AutoResetEvent(false);
    private Thread _worker;
    private volatile bool _workerStop;
    private int _pendingReadbacks;
    private FileStream _chunk;
    private int _chunkIndex;
    private StreamWriter _index;

    private struct Job
    {
        public int Slot;
        public byte[] Raw;
        public int W, H;
    }

    // ───────────────────────── 켜기 / 끄기 ─────────────────────────

    public static void Begin()
    {
        if (IsRecording) return;
        if (_instance == null)
        {
            var go = new GameObject("Showcase Recorder");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ShowcaseRecorder>();
        }
        _instance.StartRecording();
    }

    public static void End()
    {
        if (_instance != null && _instance._recording) _instance.StopRecording();
    }

    private void OnDestroy()
    {
        if (_recording) StopRecording();
        if (_instance == this) _instance = null;
    }

    private void OnApplicationQuit()
    {
        if (_recording) StopRecording();
    }

    private void StartRecording()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            foreach (string f in Directory.GetFiles(Folder))
                if (!f.EndsWith(".flag")) File.Delete(f);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Recorder] 폴더 준비 실패: " + e.Message);
            return;
        }

        _frames = 0;
        _lastSlot = -1;
        _chunkIndex = 0;
        _pendingReadbacks = 0;
        _chunk = new FileStream(Path.Combine(Folder, "frames_000.bin"), FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 20);
        _index = new StreamWriter(Path.Combine(Folder, "index.txt"), false, new UTF8Encoding(false));

        _workerStop = false;
        _worker = new Thread(WorkerLoop) { IsBackground = true, Name = "Showcase JPG" };
        _worker.Start();

        // 소리: AudioListener 에 붙어 최종 소리를 받아 적는다
        AudioListener listener = FindAnyObjectByType<AudioListener>();
        if (listener != null)
        {
            _tap = listener.gameObject.GetComponent<ShowcaseAudioTap>();
            if (_tap == null) _tap = listener.gameObject.AddComponent<ShowcaseAudioTap>();
            _tap.Begin();
        }
        else Debug.LogWarning("[Recorder] AudioListener 가 없어 소리는 녹음하지 않습니다.");

        _start = Time.realtimeSinceStartupAsDouble;
        _recording = true;
        StartCoroutine(CaptureLoop());
        Debug.Log("[Recorder] 녹화 시작 → " + Folder);
    }

    private void StopRecording()
    {
        _recording = false;
        double length = Time.realtimeSinceStartupAsDouble - _start;

        // 소리 저장
        if (_tap != null)
        {
            try { _tap.EndAndSave(Path.Combine(Folder, "audio.wav")); }
            catch (Exception e) { Debug.LogWarning("[Recorder] 소리 저장 실패: " + e.Message); }
            _tap = null;
        }

        // 남은 프레임 마무리
        AsyncGPUReadback.WaitAllRequests();
        _workerStop = true;
        _signal.Set();
        if (_worker != null) _worker.Join(30000);
        _worker = null;

        try
        {
            _chunk?.Flush(); _chunk?.Dispose(); _chunk = null;
            _index?.Flush(); _index?.Dispose(); _index = null;
            File.WriteAllText(Path.Combine(Folder, "info.txt"),
                string.Format(CultureInfo.InvariantCulture,
                    "fps={0}\nwidth={1}\nheight={2}\nframes={3}\nseconds={4:F2}\ngraphics={5}\nuvStartsAtTop={6}\n",
                    Fps, _width, _height, _frames, length, SystemInfo.graphicsDeviceType, SystemInfo.graphicsUVStartsAtTop));
            File.WriteAllText(Path.Combine(Folder, "done.flag"), "ok");
        }
        catch (Exception e) { Debug.LogWarning("[Recorder] 마무리 실패: " + e.Message); }

        if (_full != null) { _full.Release(); Destroy(_full); _full = null; }
        if (_small != null) { _small.Release(); Destroy(_small); _small = null; }
        Debug.Log($"[Recorder] 녹화 끝: {_frames}프레임, {length:F1}초 → {Folder}");
    }

    // ───────────────────────── 화면 ─────────────────────────

    private IEnumerator CaptureLoop()
    {
        var endOfFrame = new WaitForEndOfFrame();
        while (_recording)
        {
            yield return endOfFrame;
            if (!_recording) break;

            int slot = (int)((Time.realtimeSinceStartupAsDouble - _start) * Fps);
            if (slot <= _lastSlot) continue;
            if (_pendingReadbacks > 12) continue; // 밀리면 이번 칸은 건너뛴다 (앞 프레임이 길게 보인다)
            _lastSlot = slot;
            CaptureFrame(slot);
        }
    }

    private void CaptureFrame(int slot)
    {
        int sw = Screen.width, sh = Screen.height;
        if (sw <= 0 || sh <= 0) return;

        if (_full == null || _full.width != sw || _full.height != sh)
        {
            if (_full != null) { _full.Release(); Destroy(_full); }
            _full = new RenderTexture(sw, sh, 0, RenderTextureFormat.ARGB32);
        }

        int w = sw, h = sh;
        if (w > MaxWidth) { h = Mathf.RoundToInt(h * (MaxWidth / (float)w)); w = MaxWidth; }
        w &= ~1; h &= ~1; // 짝수 (영상 인코더 조건)
        if (_small == null || _small.width != w || _small.height != h)
        {
            if (_small != null) { _small.Release(); Destroy(_small); }
            _small = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
        }
        if (_width == 0) { _width = w; _height = h; }
        if (w != _width || h != _height) return; // 녹화 중 창 크기가 바뀌면 그 프레임은 버린다

        ScreenCapture.CaptureScreenshotIntoRenderTexture(_full);
        Graphics.Blit(_full, _small);

        Interlocked.Increment(ref _pendingReadbacks);
        AsyncGPUReadback.Request(_small, 0, TextureFormat.RGB24, req =>
        {
            Interlocked.Decrement(ref _pendingReadbacks);
            if (req.hasError) return;
            byte[] raw = req.GetData<byte>().ToArray();
            _queue.Enqueue(new Job { Slot = slot, Raw = raw, W = w, H = h });
            _signal.Set();
        });
    }

    private void WorkerLoop()
    {
        while (true)
        {
            while (_queue.TryDequeue(out Job job))
            {
                try
                {
                    byte[] jpg = ImageConversion.EncodeArrayToJPG(job.Raw, GraphicsFormat.R8G8B8_SRGB, (uint)job.W, (uint)job.H, 0, JpgQuality);
                    if (_chunk.Length + jpg.Length > ChunkBytes)
                    {
                        _chunk.Flush(); _chunk.Dispose();
                        _chunkIndex++;
                        _chunk = new FileStream(Path.Combine(Folder, $"frames_{_chunkIndex:000}.bin"), FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 20);
                    }
                    long offset = _chunk.Position;
                    _chunk.Write(jpg, 0, jpg.Length);
                    _index.WriteLine($"{job.Slot} {_chunkIndex} {offset} {jpg.Length}");
                    _frames++;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Recorder] 프레임 저장 실패: " + e.Message);
                }
            }
            if (_workerStop && _queue.IsEmpty) break;
            _signal.WaitOne(100);
        }
    }

}
