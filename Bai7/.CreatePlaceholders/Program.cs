var folder = @"C:\Thung Tuan Bang - DTC245200302\Bai7\anh";
Directory.CreateDirectory(folder);

var png = Convert.FromBase64String(
    "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

string[] names =
[
    "B1", "B2", "B3", "B4", "B5", "B6", "B7",
    "PT1", "PT2a", "PT2b", "PT3", "PT4a", "PT4b"
];

foreach (var name in names)
    File.WriteAllBytes(Path.Combine(folder, $"{name}.png"), png);

Console.WriteLine($"Da tao {names.Length} file PNG trong {folder}");
