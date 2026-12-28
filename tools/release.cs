// keys: creates or loads your private signing key.  sign: writes dist/version.json.  Run from the tools folder.
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;

var keyFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MiniPlayer-signing", "private.pem");
var publicFile = "../update/public.pem";
using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
if (File.Exists(keyFile)) key.ImportFromPem(File.ReadAllText(keyFile));
else if (File.Exists(publicFile))
{
    Console.WriteLine($"Your private key is missing. Copy your backup of private.pem to {keyFile}");
    return 1;
}
else
{
    Directory.CreateDirectory(Path.GetDirectoryName(keyFile)!);
    File.WriteAllText(keyFile, key.ExportPkcs8PrivateKeyPem());
    Console.WriteLine($"NEW SIGNING KEY: {keyFile}  -  back it up and never share it.");
}

var publicKey = key.ExportSubjectPublicKeyInfoPem();
if (args[0] == "keys")
{
    if (File.Exists(publicFile) && File.ReadAllText(publicFile).ReplaceLineEndings() != publicKey.ReplaceLineEndings())
    {
        Console.WriteLine("The private key does not match update/public.pem. Users could not install this build's updates.");
        return 1;
    }
    File.WriteAllText(publicFile, publicKey);
    return 0;
}

var version = XDocument.Load("../MiniPlayer.csproj").Descendants("Version").First().Value;
var notes = JsonNode.Parse(File.ReadAllText("../update/notes.json"))!;
string en = (string)notes["en"]!, fa = (string)notes["fa"]!;
string sha;
using (var exe = File.OpenRead("../dist/MiniPlayer.exe")) sha = Convert.ToHexString(SHA256.HashData(exe));
var signature = key.SignData(Encoding.UTF8.GetBytes($"{version}\n{sha}\n{en}\n{fa}"), HashAlgorithmName.SHA256);
var manifest = new JsonObject { ["version"] = version, ["sha256"] = sha, ["signature"] = Convert.ToBase64String(signature), ["en"] = en, ["fa"] = fa };
File.WriteAllText("../dist/version.json", manifest.ToJsonString());
Console.WriteLine($"Signed version {version}.");
return 0;
