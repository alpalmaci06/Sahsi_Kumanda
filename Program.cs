using System.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

// Sunucuyu yerel ağdaki tüm cihazların erişebileceği 5050 portunda başlat
builder.WebHost.UseUrls("http://0.0.0.0:5050");

var app = builder.Build();

// wwwroot klasöründeki index.html ve statik dosyaları sun
app.UseDefaultFiles();
app.UseStaticFiles();

string tvIp = "192.168.1.105:5555";

// ADB komutlarını çalıştıran yardımcı metot
string RunAdb(string arguments)
{
    var psi = new ProcessStartInfo
    {
        FileName = "/opt/homebrew/bin/adb",
        Arguments = arguments,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true
    };

    using var process = Process.Start(psi);
    process?.WaitForExit(2000);
    return process?.StandardOutput.ReadToEnd() ?? "";
}

// Sunucu açılırken TV'ye otomatik bağlanmayı dene
RunAdb($"connect {tvIp}");

// 1. Temel Tuş Komutları
app.MapPost("/api/key/{code:int}", (int code) =>
{
    RunAdb($"-s {tvIp} shell input keyevent {code}");
    return Results.Ok(new { status = "sent", keycode = code });
});

// 2. Uygulama Kısayolları (Netflix ve YouTube)
app.MapPost("/api/app/{name}", (string name) =>
{
    string packageName = name.ToLower() switch
    {
        "youtube" => "com.google.android.youtube.tv",
        "netflix" => "com.netflix.ninja",
        _ => ""
    };

    if (string.IsNullOrEmpty(packageName))
        return Results.BadRequest(new { error = "Bilinmeyen uygulama" });

    RunAdb($"-s {tvIp} shell monkey -p {packageName} -c android.intent.category.LEANBACK_LAUNCHER 1");
    return Results.Ok(new { status = "launched", app = name });
});

// 3. TV'ye Klavye Metni Gönderme
app.MapPost("/api/text", async (HttpRequest req) =>
{
    using var reader = new StreamReader(req.Body);
    var text = await reader.ReadToEndAsync();
    if (!string.IsNullOrWhiteSpace(text))
    {
        var escaped = text.Trim().Replace(" ", "%s").Replace("\"", "");
        RunAdb($"-s {tvIp} shell input text \"{escaped}\"");
    }
    return Results.Ok(new { status = "text_sent" });
});

// 4. Kopan ADB Bağlantısını Yenileme
app.MapPost("/api/reconnect", () =>
{
    var output = RunAdb($"connect {tvIp}");
    return Results.Ok(new { result = output.Trim() });
});

app.Run();
