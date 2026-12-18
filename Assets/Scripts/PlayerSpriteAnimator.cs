using UnityEngine;

/// <summary>
/// 플레이어 그림을 바라보는 방향·움직임에 맞춰 바꾼다. GridPlayer 가 스스로 붙인다 (씬 수정 불필요).
///  - PlayerImage 한 장에 4방향이 가로로 이어져 있다: [0]앞(아래) [1]뒤(위) [2]왼쪽 [3]오른쪽
///    (플레이어 SpriteRenderer 에 넣어 둔 그림의 원본 텍스처를 4칸으로 잘라 쓴다. 가로가 세로의 4배가 아니면 예전처럼 좌우 반전만)
///  - 이동: 한 칸 갈 때마다 통통 뛰며 좌우로 살짝 기울어진다 (걸음)
///  - 가만히 있을 때: 숨 쉬듯 아주 살짝 위아래로
///  - 방향을 바꿀 때: 작게 한 번 들썩
/// 그림은 자식 오브젝트 "Body" 로 옮겨 그린다 (본체 위치·크기는 GridPlayer / 방 맞춤이 관리하므로 건드리지 않기 위해).
/// </summary>
[DefaultExecutionOrder(100)]
public class PlayerSpriteAnimator : MonoBehaviour
{
    [Header("걸음")]
    [SerializeField] private float _stepTime = 0.2f;     // 한 걸음 통통 시간
    [SerializeField] private float _hopHeight = 0.14f;   // 그림 높이 대비
    [SerializeField] private float _stepTilt = 7f;       // 걸음마다 좌우 기울기 (도)

    [Header("대기")]
    [SerializeField] private float _idleBob = 0.025f;    // 그림 높이 대비
    [SerializeField] private float _idleSpeed = 2.2f;

    [Header("방향 전환")]
    [SerializeField] private float _turnHop = 0.06f;
    [SerializeField] private float _turnTime = 0.12f;

    private GridPlayer _player;
    private SpriteRenderer _body;
    private Sprite[] _dirSprites;  // 0 앞(아래) 1 뒤(위) 2 왼쪽 3 오른쪽
    private Vector3 _lastPos;
    private float _stepStart = -10f;
    private float _turnStart = -10f;
    private int _stepCount;
    private bool _wasMoving;
    private Vector2Int _lastFacing;

    private float AnimationTime => _player && _player.Training ? Time.unscaledTime : Time.time;

    private const string SkinKey = "gd.wardrobe.skin";
    public int EquippedSkin => Mathf.Clamp(PlayerPrefs.GetInt(SkinKey, 0), 0, 2);
    private readonly Texture2D[] _sheets = new Texture2D[3];
    private Sprite _source;

    public Texture2D SkinSheet(int index)
    {
        if (_sheets[index]) return _sheets[index];
        var src = _sheets[0];
        var pixels = src.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            var c = pixels[i];
            if (c.a == 0) continue;
            // 방향별로 원본 도트의 색이 다르다. 눈과 피부, 외곽선은 남기고 의상만 명도별로 바꾼다.
            int row = src.height - 1 - i / src.width;
            bool trim = c.r > 150 && c.g > 85 && c.b * 2 < c.r;
            bool fabric = (row <= 11 || (row >= 16 && row <= 24)) &&
                          c.r >= 34 && c.r < 125 && c.b <= c.r + 6;
            if (!trim && !fabric) continue;
            int shade = trim ? (c.g >= 198 ? 2 : 1)
                             : c.g < 42 ? 5 : c.g < 58 ? 0 : c.g < 75 ? 3 : 4;
            int rgb = Palettes[index - 1][shade];
            pixels[i] = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, c.a);
        }
        var sheet = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        sheet.filterMode = FilterMode.Point;
        sheet.wrapMode = TextureWrapMode.Clamp;
        sheet.SetPixels32(pixels);
        sheet.Apply(false, false);
        return _sheets[index] = sheet;
    }

    private static readonly int[][] Palettes =
    {
        new[] { 0x124558, 0x48edc4, 0xb1ffed, 0x15677a, 0x22979b, 0x102b43 },
        new[] { 0x64183b, 0xff685a, 0xffb06f, 0x972349, 0xc74153, 0x400f2d }
    };

    public void EquipSkin(int index)
    {
        if (index < 0 || index >= _sheets.Length) return;
        PlayerPrefs.SetInt(SkinKey, index);
        PlayerPrefs.Save();
        SetSheet(index);
        if (_player && GameManager.HasInstance && GameManager.Instance.InLobby)
            _player.Face(Vector2Int.down);
        ApplyDirection();
        _turnStart = AnimationTime;
    }

    private void SetSheet(int index)
    {
        if (_dirSprites != null)
            foreach (var s in _dirSprites) if (s) Destroy(s);
        _dirSprites = SliceDirections(_source, SkinSheet(index));
    }

    private void Awake()
    {
        _player = GetComponent<GridPlayer>();
        SpriteRenderer root = GetComponent<SpriteRenderer>();
        if (root == null) { enabled = false; return; }

        // 그림을 자식으로 옮긴다
        var go = new GameObject("Body");
        go.transform.SetParent(transform, false);
        _body = go.AddComponent<SpriteRenderer>();
        _body.sprite = root.sprite;
        _body.color = root.color;
        _body.sharedMaterial = root.sharedMaterial;
        _body.sortingLayerID = root.sortingLayerID;
        _body.sortingOrder = root.sortingOrder;
        _body.maskInteraction = root.maskInteraction;
        _body.enabled = root.enabled;
        DestroyImmediate(root);

        _source = _body.sprite;
        if (_source)
        {
            _sheets[0] = _source.texture;
            SetSheet(_player != null && _player.Training ? 0 : EquippedSkin);
        }
        _lastPos = transform.position;
        if (_player != null)
        {
            _lastFacing = _player.Facing;
            _player.FacingChanged += OnFacingChanged;
        }
        ApplyDirection();
    }

    private void OnDestroy()
    {
        if (_player != null) _player.FacingChanged -= OnFacingChanged;
        if (_dirSprites != null)
            foreach (var s in _dirSprites) if (s) Destroy(s);
        for (int i = 1; i < _sheets.Length; i++) if (_sheets[i]) Destroy(_sheets[i]);
    }

    // 4방향 시트 자르기 (가로 4칸, 정사각 칸)
    private static Sprite[] SliceDirections(Sprite source, Texture2D tex)
    {
        if (source == null) return null;
        if (tex == null || tex.width != tex.height * 4) return null;

        int size = tex.height;
        var sprites = new Sprite[4];
        Vector2 pivot = new Vector2(source.pivot.x / source.rect.width, source.pivot.y / source.rect.height);
        for (int i = 0; i < 4; i++)
        {
            sprites[i] = Sprite.Create(tex, new Rect(i * size, 0, size, size), pivot, source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprites[i].name = "PlayerDir_" + i;
        }
        return sprites;
    }

    private void OnFacingChanged(Vector2Int dir)
    {
        _turnStart = AnimationTime;
        ApplyDirection();
    }

    private void ApplyDirection()
    {
        if (_body == null || _player == null) return;
        Vector2Int f = _player.Facing;
        if (_dirSprites != null)
        {
            int index = f.y < 0 ? 0 : f.y > 0 ? 1 : f.x < 0 ? 2 : 3;
            _body.sprite = _dirSprites[index];
            _body.flipX = false;
        }
        else if (f.x != 0)
        {
            _body.flipX = f.x < 0; // 4방향 그림이 아니면 예전처럼 좌우 반전
        }
    }

    private void LateUpdate()
    {
        if (_body == null) return;

        // 같은 방향으로 다시 Face 해도 이벤트가 없으므로 매 프레임 맞춘다
        if (_player != null && _player.Facing != _lastFacing)
        {
            _lastFacing = _player.Facing;
            ApplyDirection();
        }

        // 걸음 시작 감지: GridPlayer 이동 중이거나 (카드 돌진 등) 위치가 바뀌었을 때
        bool moving = (_player != null && _player.IsMoving) || (transform.position - _lastPos).sqrMagnitude > 1e-6f;
        _lastPos = transform.position;
        if (moving && !_wasMoving && AnimationTime - _stepStart > _stepTime * 0.6f)
        {
            _stepStart = AnimationTime;
            _stepCount++;
        }
        else if (moving && AnimationTime - _stepStart >= _stepTime)
        {
            _stepStart = AnimationTime; // 계속 이동 중이면 다음 걸음
            _stepCount++;
        }
        _wasMoving = moving;

        float height = _body.sprite != null ? _body.sprite.bounds.size.y : 1f;
        float y = 0f, tilt = 0f;

        float st = (AnimationTime - _stepStart) / _stepTime;
        if (st >= 0f && st < 1f)
        {
            y = Mathf.Sin(st * Mathf.PI) * _hopHeight * height;
            tilt = Mathf.Sin(st * Mathf.PI) * _stepTilt * ((_stepCount & 1) == 0 ? 1f : -1f);
        }
        else
        {
            float tt = (AnimationTime - _turnStart) / _turnTime;
            if (tt >= 0f && tt < 1f) y = Mathf.Sin(tt * Mathf.PI) * _turnHop * height;
            else y = (Mathf.Sin(AnimationTime * _idleSpeed * Mathf.PI) * 0.5f + 0.5f) * _idleBob * height;
        }

        // 픽셀 그림이 흐려지지 않게 그림 1픽셀 단위로 맞춘다
        if (_body.sprite != null && _body.sprite.pixelsPerUnit > 0f)
        {
            float px = 1f / _body.sprite.pixelsPerUnit;
            y = Mathf.Round(y / px) * px;
        }

        _body.transform.localPosition = new Vector3(0f, y, 0f);
        _body.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
    }
}
