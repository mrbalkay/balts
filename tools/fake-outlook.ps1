# Klasik Outlook'un uygulamanın kullandığı kısmını taklit eder; yalnızca CI içindir.
# $Dir\mails.txt satırları: kimlik|gönderen|konu  (en yeni en üstte). Açılan öğe $Dir\opened.txt dosyasına yazılır.
# $Dir\meetings.txt satırları: kimlik|konu|başlangıç (yyyy-MM-dd HH:mm)|dakika|yer|yinelenen (0/1)|durum. Dosya yoksa takvim boştur.
param([string]$Dir)
Add-Type -TypeDefinition @'
using System; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Collections.Generic;
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeColumns { public List<string> Names = new List<string>();
  public void RemoveAll() { Names.Clear(); } public object Add(string n) { Names.Add(n); return this; } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeTable { FakeColumns c = new FakeColumns();
  public object Columns { get { return c; } } public void Sort(string p, bool d) { }
  public object GetArray(int max) { var l = File.ReadAllLines(Fake.Dir + "\\mails.txt").Take(max).ToArray(); if (l.Length == 0) return null;
    var a = new object[l.Length, c.Names.Count];
    for (int r = 0; r < l.Length; r++) { var p = l[r].Split('|');
      for (int k = 0; k < c.Names.Count; k++) switch (c.Names[k]) { case "EntryID": a[r,k] = p[0]; break; case "SenderName": a[r,k] = p[1]; break;
        case "Subject": a[r,k] = p[2]; break; case "ReceivedTime": a[r,k] = new DateTime(2026,1,1).AddMinutes(int.Parse(p[0])); break; case "UnRead": a[r,k] = true; break; } }
    return a; } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeFolder { public object GetTable() { return new FakeTable(); } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeStore { public string StoreID { get { return "hesap1"; } }
  public object GetDefaultFolder(int n) { if (n != 6) throw new ArgumentException(); return new FakeFolder(); } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeStores { public int Count { get { return 1; } } public object Item(int i) { return new FakeStore(); } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeItem { public string Id; public object GetRecurrencePattern() { return new FakePattern { Id = Id }; } public void Display() { File.WriteAllText(Fake.Dir + "\\opened.txt", Id); } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeMeeting { public string[] P; DateTime S { get { return DateTime.ParseExact(P[2], "yyyy-MM-dd HH:mm", null); } }
  public string EntryID { get { return P[0]; } } public string Subject { get { return P[1]; } } public DateTime Start { get { return S; } } public DateTime End { get { return S.AddMinutes(int.Parse(P[3])); } }
  public string Location { get { return P[4]; } } public bool AllDayEvent { get { return P[3] == "1440"; } } public bool IsRecurring { get { return P[5] == "1"; } } public int MeetingStatus { get { return int.Parse(P[6]); } } public int ResponseStatus { get { return 0; } } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeItems { int i; string[] l = new string[0]; public bool IncludeRecurrences { get; set; } public bool Sorted; public void Sort(string p) { Sorted = p == "[Start]"; }
  public object Restrict(string f) { File.WriteAllText(Fake.Dir + "\\filter.txt", f + " " + Sorted + " " + IncludeRecurrences); var x = new FakeItems(); if (File.Exists(Fake.Dir + "\\meetings.txt")) x.l = File.ReadAllLines(Fake.Dir + "\\meetings.txt"); return x; }
  public object GetFirst() { i = 0; return GetNext(); } public object GetNext() { return i < l.Length ? new FakeMeeting { P = l[i++].Split('|') } : null; } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeCalendar { public object Items { get { return new FakeItems(); } } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeExceptions { public int Count { get { return 0; } } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakePattern { public string Id; public object Exceptions { get { return new FakeExceptions(); } } public object GetOccurrence(DateTime d) { return new FakeItem { Id = Id + "@" + d.ToString("HH:mm") }; } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeSession { public object GetDefaultFolder(int n) { if (n != 9) throw new ArgumentException(); return new FakeCalendar(); } public object Stores { get { return new FakeStores(); } }
  public object GetItemFromID(string id, [Optional] object store) { return new FakeItem { Id = (store is string ? store + "/" : "") + id }; } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeApp { public object Session { get { return new FakeSession(); } } }
public static class Fake { public static string Dir;
  [DllImport("oleaut32.dll")] static extern int RegisterActiveObject([MarshalAs(UnmanagedType.IUnknown)] object o, ref Guid c, uint f, out uint r);
  public static int Register(string dir, Guid c) { Dir = dir; uint r; return RegisterActiveObject(new FakeApp(), ref c, 0, out r); } }
'@
"kayıt: $([Fake]::Register($Dir, [Guid]'{0006F03A-0000-0000-C000-000000000046}'))"
while ($true) { Start-Sleep 1 }
