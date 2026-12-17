using System.Collections.Generic;

/// <summary>
/// 글자 입력 창(치트 검색 등)이 열려 있는 동안 캐릭터 이동 같은 게임 키 입력을 막는다.
///  InputBlock.Take(this) / InputBlock.Release(this),  확인: InputBlock.Active
/// </summary>
public static class InputBlock
{
    private static readonly HashSet<object> Owners = new HashSet<object>();

    public static bool Active
    {
        get
        {
            Owners.RemoveWhere(o => o == null || (o is UnityEngine.Object u && u == null));
            return Owners.Count > 0;
        }
    }

    public static void Take(object owner) { if (owner != null) Owners.Add(owner); }
    public static void Release(object owner) { if (owner != null) Owners.Remove(owner); }
}
