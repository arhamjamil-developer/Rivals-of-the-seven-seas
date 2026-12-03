using System; using System.Linq; using System.Reflection; using System.Threading.Tasks;
using UnityEditor; using UnityEngine; using UnityEngine.SceneManagement;
using Rivals.Battlefield; using Rivals.Harbor;
public static class Shots {
  static Assembly Ed => typeof(Editor).Assembly;
  public static string SetSize(int w, int h) {
    var sizesT = Ed.GetType("UnityEditor.GameViewSizes");
    var inst = typeof(ScriptableSingleton<>).MakeGenericType(sizesT).GetProperty("instance").GetValue(null);
    var groupT = (GameViewSizeGroupType)sizesT.GetProperty("currentGroupType").GetValue(inst);
    var group = sizesT.GetMethod("GetGroup").Invoke(inst, new object[]{ (int)groupT });
    var gT = group.GetType(); var gvsT = Ed.GetType("UnityEditor.GameViewSize");
    int total = (int)gT.GetMethod("GetTotalCount").Invoke(group, null), idx = -1;
    for (int i = 0; i < total; i++) { var s = gT.GetMethod("GetGameViewSize").Invoke(group, new object[]{i});
      if ((int)gvsT.GetProperty("width").GetValue(s) == w && (int)gvsT.GetProperty("height").GetValue(s) == h && (int)gvsT.GetProperty("sizeType").GetValue(s) == 1) idx = i; }
    if (idx < 0) {
      var typeT = Ed.GetType("UnityEditor.GameViewSizeType");
      var size = Activator.CreateInstance(gvsT, Enum.ToObject(typeT, 1), w, h, $"Store {w}x{h}");
      gT.GetMethod("AddCustomSize").Invoke(group, new[]{ size }); idx = total;
    }
    var gv = EditorWindow.GetWindow(Ed.GetType("UnityEditor.GameView"));
    gv.GetType().GetMethod("SizeSelectionCallback", BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).Invoke(gv, new object[]{ idx, null });
    gv.Repaint();
    return $"{groupT} idx={idx}";
  }
  static async Task Frames(int n) { int f = Time.frameCount + n; for (int i = 0; i < 400 && Time.frameCount < f; i++) await Task.Delay(20); }
  static async Task Seconds(float s) { float end = Time.time + s; for (int i = 0; i < 2000 && Time.time < end; i++) await Task.Delay(20); }
  static async Task<T> Find<T>() where T : UnityEngine.Object { for (int i = 0; i < 100; i++) { var o = UnityEngine.Object.FindAnyObjectByType<T>(); if (o) return o; await Task.Delay(100); } return null; }

  public static async Task<string> Freeze() { Time.timeScale = 0; await Frames(3); return "frozen"; }
  public static async Task<string> Settle() { await Frames(4); return $"screen {Screen.width}x{Screen.height}"; }

  public static async Task<string> Battle(int mission, string plan, float total) {
    Time.timeScale = 1;
    VoyageCampaign.Select(VoyageCampaign.Get(mission), false);
    SceneManager.LoadScene("SampleScene");
    await Frames(5);
    var m = await Find<PirateMatch>();
    for (int i = 0; i < 50 && m.Run == null; i++) await Task.Delay(100);
    if (m.Run.Phase == DefensePhase.Ready) typeof(PirateMatch).GetMethod("BeginRun", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(m, null);
    // plan: "t:card:col:row;..."  deploy at time t
    var steps = plan.Split(';').Select(p => p.Split(':').Select(float.Parse).ToArray()).ToList();
    Time.timeScale = 2;
    float start = Time.time; string log = "";
    while (Time.time - start < total && m.Run.Phase == DefensePhase.Playing) {
      foreach (var st in steps.ToList()) {
        if (m.Run.Elapsed < st[0]) continue;
        int card = (int)st[1]; var cell = new Vector2Int((int)st[2], (int)st[3]);
        if (!m.Run.CardReady(card) || m.Run.At(cell) != null) continue;
        m.SelectCard(card); m.TapCell(cell); m.TapCell(cell);
        log += $"deployed {card}@{cell} t={m.Run.Elapsed:0.0}; "; steps.Remove(st);
      }
      await Frames(1);
    }
    Time.timeScale = 0; await Frames(3);
    return $"{m.Run.Mission?.Name} t={m.Run.Elapsed:0.0} hull={m.Run.Hull} phase={m.Run.Phase} {log}";
  }

  public static async Task<string> Harbor(bool chart) {
    Time.timeScale = 1;
    SceneManager.LoadScene("MainMenu");
    var h = await Find<HarborMenu>();
    await Seconds(1.5f);
    if (chart) { typeof(HarborMenu).GetMethod("OpenPanel", BindingFlags.NonPublic|BindingFlags.Instance)
        .Invoke(h, new object[]{ typeof(HarborMenu).GetField("chart", BindingFlags.NonPublic|BindingFlags.Instance).GetValue(h) }); await Seconds(.6f); }
    return "harbor";
  }

  public static async Task<string> Roster(int index, int pose) {
    Time.timeScale = 1;
    SceneManager.LoadScene("Pirate Roster Preview");
    var p = await Find<Rivals.Characters.PirateRosterPreview>();
    await Frames(3);
    typeof(Rivals.Characters.PirateRosterPreview).GetMethod("Select", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(p, new object[]{ index });
    await Seconds(.4f);
    return p.DisplayedUnit.DisplayName;
  }
}
