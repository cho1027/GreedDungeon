using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 상자 화면의 자식만 조작한다. 보상 선정과 방 상태는 SpecialRoomUI가 관리한다.
internal static class ChestOpening
{
    // 원본 두 그림의 공통 경첩은 아래에서 약 31% 지점에 있다.
    private const float Hinge = 0.31f;

    public static IEnumerator Play(RawImage art, Texture2D opened, System.Action finished)
    {
        var root = art.rectTransform;
        var closed = art.texture;
        var lid = Layer<RawImage>(root, "Lid", new Vector2(.5f, Hinge));
        lid.rectTransform.pivot = new Vector2(.5f, 0);
        lid.uvRect = new Rect(0, Hinge, 1, 1 - Hinge);
        lid.texture = closed;
        var cover = Layer<Image>(root, "Backdrop", new Vector2(.5f, Hinge));
        cover.rectTransform.pivot = new Vector2(.5f, 0);
        cover.rectTransform.sizeDelta = new Vector2(root.rect.width, root.rect.height * (1 - Hinge));
        cover.color = Color.black;
        cover.transform.SetAsFirstSibling();

        var seam = Layer<Image>(root, "Golden seam", new Vector2(.5f, Hinge));
        var sparks = new Image[14];
        var origins = new Vector2[sparks.Length];
        var velocities = new Vector2[sparks.Length];
        // 연출용 난수는 카드나 던전 생성 난수와 분리한다.
        var random = new System.Random(42);
        for (int i = 0; i < sparks.Length; i++)
        {
            sparks[i] = Layer<Image>(root, "Ember", new Vector2(.5f, Hinge));
            origins[i] = new Vector2(random.Next(-88, 89), 0);
            velocities[i] = new Vector2(random.Next(-180, 181), random.Next(260, 510));
        }

        const float release = .22f, end = .96f;
        for (float t = 0; t < end; t += Time.deltaTime)
        {
            float lift = Mathf.Clamp01((t - release) / .26f);
            float height;
            if (t < release)
            {
                float p = t / release;
                height = 1 - .94f * Mathf.SmoothStep(0, 1, p);
                lid.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(6 * Mathf.PI * p) * 3, 0);
            }
            else
            {
                art.texture = opened;
                lid.texture = opened;
                lid.rectTransform.anchoredPosition = Vector2.zero;
                float u = lift - 1;
                height = 1 + .94f * u * u * (2.2f * u + 1.2f);
            }
            lid.rectTransform.sizeDelta = new Vector2(root.rect.width, root.rect.height * (1 - Hinge) * height);
            float flash = Mathf.Clamp01(t / release) * (1 - lift);
            seam.rectTransform.sizeDelta = new Vector2(242 * Mathf.Clamp01(t / .15f), 2 + 12 * flash * flash);
            seam.color = new Color(1, .84f, .42f, flash);
            for (int i = 0; i < sparks.Length; i++)
            {
                float age = t - release - (i % 4) * .035f;
                float fade = Mathf.Clamp01(1 - age / .62f);
                var spark = sparks[i];
                spark.rectTransform.anchoredPosition = origins[i] + velocities[i] * age + Vector2.down * (240 * age * age);
                spark.rectTransform.sizeDelta = Vector2.one * ((6 + i % 5) * fade);
                spark.color = new Color(1, .65f + .3f * fade, .25f, age < 0 ? 0 : fade);
            }
            yield return null;
        }
        finished();
    }

    private static T Layer<T>(RectTransform root, string name, Vector2 anchor) where T : Graphic
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(root, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = Vector2.zero;
        var graphic = go.AddComponent<T>();
        graphic.raycastTarget = false;
        return graphic;
    }
}
