# Klasik Outlook'un uygulamanın kullandığı kısmını taklit eder; yalnızca CI içindir.
# $Dir\mails.txt satırları: kimlik|gönderen|konu  (en yeni en üstte). Açılan e-posta $Dir\opened.txt dosyasına yazılır.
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
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeItem { public string Id; public void Display() { File.WriteAllText(Fake.Dir + "\\opened.txt", Id); } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeSession { public object Stores { get { return new FakeStores(); } }
  public object GetItemFromID(string id, string store) { return new FakeItem { Id = store + "/" + id }; } }
[ComVisible(true), ClassInterface(ClassInterfaceType.AutoDispatch)] public class FakeApp { public object Session { get { return new FakeSession(); } } }
public static class Fake { public static string Dir;
  [DllImport("oleaut32.dll")] static extern int RegisterActiveObject([MarshalAs(UnmanagedType.IUnknown)] object o, ref Guid c, uint f, out uint r);
  public static int Register(string dir, Guid c) { Dir = dir; uint r; return RegisterActiveObject(new FakeApp(), ref c, 0, out r); } }
'@
"kayıt: $([Fake]::Register($Dir, [Guid]'{0006F03A-0000-0000-C000-000000000046}'))"
while ($true) { Start-Sleep 1 }
