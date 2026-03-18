using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using TinyJson;
//using static System.Net.WebRequestMethods;

class Program
{
    private static BackgroundWorker backgroundWorker;
    private static string currentDownloadUrl;
    private static string currentDownloadFile;
    private static Dictionary<string, string> currentModJson;
    private static string currentModJsonFileName;
    private static List<Action> onWorkCompleted = new List<Action>();

    private static string currentBepInExMod = "";
    private static string currentIngameMod = "";
    private static string currentBepInExModsBackup = "";
    private static string currentIngameModsBackup = "";
    private static int currentBepInExModsBackupIndex = 0;
    private static int currentIngameModsBackupIndex = 0;

    private static string[] currentBepInExModsBackups = null;
    private static string[] currentIngameModsBackups = null;

    private static Dictionary<string, string> currentBepInExModsHelp = new Dictionary<string, string>();
    private static Dictionary<string, string> currentIngameModsHelp = new Dictionary<string, string>();

    private static void init()
    {
        backgroundWorker = new BackgroundWorker();
        backgroundWorker.WorkerReportsProgress = true;
        backgroundWorker.DoWork += backgroundWorker_DoWork;
        backgroundWorker.ProgressChanged += backgroundWorker_ProgressChanged;
        backgroundWorker.RunWorkerCompleted += backgroundWorker_RunWorkerCompleted;
    }

    private static void backgroundWorker_DoWork(object sender, DoWorkEventArgs e)
    {
        var worker = sender as BackgroundWorker;
        try
        {
            using (var client = new WebClient())
            {
                client.DownloadFile(currentDownloadUrl, currentDownloadFile);
                client.DownloadProgressChanged += (s, e) =>
                {
                    worker.ReportProgress(e.ProgressPercentage);
                };
                client.DownloadFileCompleted += (s, e) =>
                {
                    worker.ReportProgress(100);
                    // any other code to process the file
                };
            }
        }
        catch (Exception ex)
        {
            worker.ReportProgress(100);
        }
    }

    private static void backgroundWorker_ProgressChanged(object sender, ProgressChangedEventArgs e)
    {
        Console.WriteLine(e.ProgressPercentage);
    }

    private static void backgroundWorker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
    {

        if (e.Cancelled)
        {
            return;
        }
        else if (e.Error != null)
        {
            return;
        }

        for (int i = 0; i < onWorkCompleted.Count; i++)
        {
            onWorkCompleted[i].Invoke();
        }
    }

    private static void initDownloadProgressBar(string downloadUrl, string downloadFile, Action onWorkCompletedAction)
    {
        if (backgroundWorker.IsBusy)
        {
            return;
        }
        currentDownloadUrl = downloadUrl;
        currentDownloadFile = downloadFile;
        onWorkCompleted.Clear();
        onWorkCompleted.Add(onWorkCompletedAction);
        backgroundWorker.RunWorkerAsync();
    }
    private void initVersionFile(string path, string mod, bool isIngameMod)
    {
        string modFile = Path.Combine(path, mod + ".json");

        if (!File.Exists(modFile))
        {
            return;
        }

        string file = File.ReadAllText(modFile);
        Dictionary<string, string> jsonFile = new Dictionary<string, string>();

        jsonFile = file.FromJson<Dictionary<string, string>>();

        string version = "v1.0.0";
        string downloadUrl = "";
        string downloadFile = "";

        if (jsonFile.TryGetValue("version", out string modVersion))
        {
            version = modVersion;
        }
        else
        {
            return;
        }

        if (jsonFile.TryGetValue("versionurl", out string versionurl))
        {
            downloadUrl = versionurl;
        }
        else
        {
            return;
        }

        if (jsonFile.TryGetValue("versionfile", out string versionfile))
        {
            downloadFile = versionfile;
        }
        else
        {
            return;
        }

        if (File.Exists(downloadFile))
        {
            File.Delete(downloadFile);
        }

        string downloadUrlMod = "";
        string downloadFileMod = "";

        if (jsonFile.TryGetValue("downloadurl", out string downloadUrlReal))
        {
            downloadUrlMod = downloadUrlReal;
        }
        else
        {
            return;
        }

        if (jsonFile.TryGetValue("downloadfile", out string downloadFileReal))
        {
            downloadFileMod = downloadFileReal;
        }
        else
        {
            return;
        }

        currentModJson = jsonFile;
        currentModJsonFileName = modFile;

        string defaultText = "";

        Action downloadModCompletedAction = () =>
        {
            string zipPath = downloadFileMod;
            string mainAppPath = Process.GetCurrentProcess().MainModule.FileName;
            string appDir = Path.GetDirectoryName(mainAppPath);
            string extractDirectory = appDir;
            string backupName = "BepInEx";
            string backupDir = Path.Combine(extractDirectory, backupName);

            string backupDirectoryBepInEx = "BepInExMods_Backups";
            string backupDirectoryIngame = "IngameMods_Backups";

            string bepInExModsDownloads = "BepInExMods_Downloads";
            string ingameModsDownloads = "IngameMods_Downloads";

            backupDirectoryBepInEx = Path.Combine(appDir, backupDirectoryBepInEx);
            backupDirectoryIngame = Path.Combine(appDir, backupDirectoryIngame);

            bepInExModsDownloads = Path.Combine(appDir, bepInExModsDownloads);
            ingameModsDownloads = Path.Combine(appDir, ingameModsDownloads);

            Directory.CreateDirectory(backupDirectoryBepInEx);
            Directory.CreateDirectory(backupDirectoryIngame);
            Directory.CreateDirectory(bepInExModsDownloads);
            Directory.CreateDirectory(ingameModsDownloads);

            string newZipPath = isIngameMod ? ingameModsDownloads : bepInExModsDownloads;
            newZipPath = Path.Combine(newZipPath, zipPath);

            if (File.Exists(newZipPath))
            {
                File.Delete(newZipPath);
            }

            File.Move(zipPath, newZipPath);

            if (isIngameMod)
            {
                backupDir = "Assets";
                backupDir = Path.Combine(backupDir, "Mods");
                extractDirectory = Path.Combine(extractDirectory, backupDir);
                backupName = "Assets_Mods";
            }

            string bepinexdir = backupDir;
            string backupFile = "backup_" + backupName + "_" + DateTime.Now.ToString("dd_MM_yyyy_HH_mm_ss") + ".zip";

            backupFile = Path.Combine(isIngameMod ? backupDirectoryIngame : backupDirectoryBepInEx, backupFile);

            Directory.CreateDirectory(bepinexdir);

            try
            {
                ZipFile.CreateFromDirectory(bepinexdir, backupFile, CompressionLevel.SmallestSize, true);
            }
            catch
            {

            }

            reinitBackups();

            try
            {
                ZipFile.ExtractToDirectory(newZipPath, extractDirectory, Encoding.UTF8, true);
                try
                {
                    File.WriteAllText(currentModJsonFileName, currentModJson.ToJson());
                }
                catch { }
            }
            catch (Exception ex)
            {
            }
        };

        Action downloadVersionFileCompletedAction = () =>
        {
            string content = File.ReadAllText(downloadFile);
            Dictionary<string, string> contentFile = content.FromJson<Dictionary<string, string>>();
            if (contentFile.TryGetValue("version", out string modVersion))
            {
                if (modVersion != version)
                {
                   currentModJson["version"] = modVersion;
                   initDownloadProgressBar(downloadUrlMod, downloadFileMod, downloadModCompletedAction);
                }
                else
                {
                   initDownloadProgressBar(downloadUrlMod, downloadFileMod, downloadModCompletedAction);
                }
            }
        };

        initDownloadProgressBar(downloadUrl, downloadFile, downloadVersionFileCompletedAction);
    }
    static void CopyDirectory(string sourceDir, string destDir)
    {
        // Validate source directory
        if (!Directory.Exists(sourceDir))
        {
            return;
        }

        // Create destination directory if it doesn't exist
        Directory.CreateDirectory(destDir);

        // Copy all files
        foreach (string filePath in Directory.GetFiles(sourceDir))
        {
            string fileName = Path.GetFileName(filePath);
            string destFilePath = Path.Combine(destDir, fileName);

            try
            {
                File.Copy(filePath, destFilePath, overwrite: true);
            }
            catch (IOException ex)
            {
                Console.WriteLine($"Error copying file '{fileName}': {ex.Message}");
            }
        }

        // Recursively copy subdirectories
        foreach (string subDirPath in Directory.GetDirectories(sourceDir))
        {
            string subDirName = Path.GetFileName(subDirPath);
            string destSubDirPath = Path.Combine(destDir, subDirName);

            CopyDirectory(subDirPath, destSubDirPath);
        }
    }
    private static void downloadFile(string[] patchPath, string[] downloadUrl, string[] downloadFile)
    {
        int length = patchPath.Length;
        Action downloadModCompletedAction = () =>
        {
            for (int i = 0; i < length; i++) {
                Console.WriteLine("Download completed:  " + downloadFile[i]);
                Console.WriteLine("Start patching path " + patchPath[i]);

                string zipPath = downloadFile[i];
                string appDir = patchPath[i];
                string extractDirectory = appDir;

                Console.WriteLine("Extract zip file: " + zipPath);
                Console.WriteLine("Extract to directory " + extractDirectory);

                try
                {
                    ZipFile.ExtractToDirectory(zipPath, extractDirectory, Encoding.UTF8, true);
                }
                catch (Exception ex)
                {
                }

                string bitchlandModManagerDir = Path.Combine(appDir, "BitchlandModManager");

                if (use_x86_StandaloneVersion)
                {
                    bitchlandModManagerDir = Path.Combine(appDir, "BitchlandModManager_WinX86_Standalone");
                }

                if (use_x64_StandaloneVersion)
                {
                    bitchlandModManagerDir = Path.Combine(appDir, "BitchlandModManager_WinX64_Standalone");
                }

                if (!Directory.Exists(bitchlandModManagerDir))
                {
                    return;
                }

                string[] files = Directory.GetFiles(bitchlandModManagerDir);

                if (files == null || files.Length == 0)
                {
                    return;
                }

                foreach (string file in files)
                {
                    if (!File.Exists(file))
                    {
                        continue;
                    }

                    string targetFile = Path.Combine(appDir, Path.GetFileName(file));

                    Console.WriteLine("Copy file: " + targetFile);

                    File.Copy(file, targetFile, true);

                    File.Delete(file);
                }

                string[] dirs = Directory.GetDirectories(bitchlandModManagerDir);

                if (dirs == null || dirs.Length == 0)
                {
                    return;
                }

                foreach (string dir in dirs)
                {
                    if (!Directory.Exists(dir))
                    {
                        continue;
                    }

                    string targetFile = Path.Combine(appDir, Path.GetFileName(dir));

                    Console.WriteLine("Copy dir: " + targetFile);

                    CopyDirectory(dir, targetFile);

                    Directory.Delete(dir, recursive: true);
                }

                Directory.Delete(bitchlandModManagerDir, true);
                File.Delete(zipPath);
                Console.WriteLine("Patch path completed: " + patchPath[i]);
            }
        };

        Action action = buildAction(0, length, downloadUrl, downloadFile, downloadModCompletedAction);

        action.Invoke();
    }

    private static Action buildAction(int i, int length, string[] downloadUrls, string[] downloadFiles, Action lastAction)
    {
        Action nextAction = null;

        if ((i + 1) < length)
        {
            nextAction = buildAction(i + 1, length, downloadUrls, downloadFiles, lastAction);
        }
        else
        {
            nextAction = () =>
            {
                lastAction.Invoke();
            };
        }

        string downloadUrl = downloadUrls[i];
        string downloadFile = downloadFiles[i];

        Action action = () =>
        {
            initDownloadProgressBar(downloadUrl, downloadFile, nextAction);
        };

        return action;
    }

    private void download2Files(string[] downloadUrls, string[] downloadFiles)
    {
        if (downloadUrls == null || downloadFiles == null)
        {
            return;
        }

        if (downloadUrls.Length < 2 || downloadFiles.Length < 2)
        {
            return;
        }

        if (downloadUrls.Length != downloadFiles.Length)
        {
            return;
        }

        if (downloadFiles.Length % 2 != 0)
        {
            return;
        }

        Action downloadModReallyCompletedAction = () =>
        {
            string mainAppPath = Process.GetCurrentProcess().MainModule.FileName;
            string appDir = Path.GetDirectoryName(mainAppPath);
            string extractDirectory = appDir;

            initJsonDirectories();

            string[] bepInExMods = Directory.GetFiles("BepInExMods");
            string[] ingameMods = Directory.GetFiles("IngameMods");

            Dictionary<string, string> bepInExFiles = new Dictionary<string, string>();
            Dictionary<string, string> ingameModFiles = new Dictionary<string, string>();

            for (int i = 0; i < bepInExMods.Length; i++)
            {
                try
                {
                    string file = File.ReadAllText(bepInExMods[i]);
                    Dictionary<string, string> jsonFile = file.FromJson<Dictionary<string, string>>();
                    if (jsonFile == null)
                    {
                        continue;
                    }

                    if (jsonFile.TryGetValue("version", out string version))
                    {
                        bepInExFiles.Add(Path.GetFileNameWithoutExtension(bepInExMods[i]), version);
                    }
                }
                catch (Exception ex)
                {
                }
            }

            for (int i = 0; i < ingameMods.Length; i++)
            {
                try
                {
                    string file = File.ReadAllText(ingameMods[i]);
                    Dictionary<string, string> jsonFile = file.FromJson<Dictionary<string, string>>();
                    if (jsonFile == null)
                    {
                        continue;
                    }

                    if (jsonFile.TryGetValue("version", out string version))
                    {
                        ingameModFiles.Add(Path.GetFileNameWithoutExtension(ingameMods[i]), version);
                    }
                }
                catch (Exception ex)
                {
                }
            }

            for (int i = 0; i < downloadFiles.Length; i++)
            {
                try
                {
                    ZipFile.ExtractToDirectory(downloadFiles[i], extractDirectory, Encoding.UTF8, true);
                }
                catch (Exception ex)
                {
                }
            }

            string[] bepInExMods2 = Directory.GetFiles("BepInExMods");
            string[] ingameMods2 = Directory.GetFiles("IngameMods");

            for (int i = 0; i < bepInExMods2.Length; i++)
            {
                try
                {
                    string file = File.ReadAllText(bepInExMods2[i]);
                    Dictionary<string, string> jsonFile = file.FromJson<Dictionary<string, string>>();

                    if (jsonFile == null)
                    {
                        continue;
                    }

                    string key = Path.GetFileNameWithoutExtension(bepInExMods2[i]);

                    if (bepInExFiles.ContainsKey(key))
                    {
                        jsonFile["version"] = bepInExFiles[key];
                        File.WriteAllText(bepInExMods2[i], jsonFile.ToJson());
                    }
                }
                catch (Exception ex)
                {
                }
            }

            for (int i = 0; i < ingameMods2.Length; i++)
            {
                try
                {
                    string file = File.ReadAllText(ingameMods2[i]);
                    Dictionary<string, string> jsonFile = file.FromJson<Dictionary<string, string>>();

                    if (jsonFile == null)
                    {
                        continue;
                    }

                    string key = Path.GetFileNameWithoutExtension(ingameMods2[i]);

                    if (ingameModFiles.ContainsKey(key))
                    {
                        jsonFile["version"] = ingameModFiles[key];
                        File.WriteAllText(ingameMods2[i], jsonFile.ToJson());
                    }
                }
                catch (Exception ex)
                {
                }
            }

            for (int i = 0; i < downloadFiles.Length; i++)
            {
                if (File.Exists(downloadFiles[i]))
                {
                    File.Delete(downloadFiles[i]);
                }
            }
        };

        if (downloadFiles.Length == 2)
        {
            Action downloadModCompletedAction = () =>
            {
                initDownloadProgressBar(downloadUrls[1], downloadFiles[1], downloadModReallyCompletedAction);
            };

            initDownloadProgressBar(downloadUrls[0], downloadFiles[0], downloadModCompletedAction);
        }
        else if (downloadFiles.Length > 2)
        {

            int length = downloadFiles.Length;

            Action firstAction = buildAction(0, length, downloadUrls, downloadFiles, downloadModReallyCompletedAction);

            firstAction.Invoke();
        }

    }

    private void initJsonDirectories()
    {
        string mainAppPath = Process.GetCurrentProcess().MainModule.FileName;
        string appDir = Path.GetDirectoryName(mainAppPath);

        string ingameMods = Path.Combine(appDir, "IngameMods");
        string bepinexMods = Path.Combine(appDir, "BepInExMods");

        Directory.CreateDirectory(ingameMods);
        Directory.CreateDirectory(bepinexMods);
    }

    private void initJsonFiles()
    {
        initModSource("getmoremods", "https://github.com/wolfitdm/BitchlandModManager/releases/download/v1.0.0/BepInExMods.zip", "https://github.com/wolfitdm/BitchlandModManager/releases/download/v1.0.0/IngameMods.zip", "BepInExMods.zip", "IngameMods.zip");
        initModSources();
    }

    private void initModSources()
    {
        try
        {
            string mainAppPath = Process.GetCurrentProcess().MainModule.FileName;
            string appDir = Path.GetDirectoryName(mainAppPath);

            string ingameMods = Path.Combine(appDir, "IngameMods");
            string bepinexMods = Path.Combine(appDir, "BepInExMods");

            Directory.CreateDirectory(ingameMods);
            Directory.CreateDirectory(bepinexMods);

            Dictionary<string, string> getmoremodss = null;

            List<string> downloadUrls = new List<string>();
            List<string> downloadFiles = new List<string>();

            string modsSources = Path.Combine(appDir, "ModsSources");

            Directory.CreateDirectory(modsSources);

            string[] files = Directory.GetFiles(modsSources);

            if (files == null || files.Length == 0)
            {
                return;
            }

            for (int i = 0; i < files.Length; i++)
            {
                files[i] = Path.GetFileNameWithoutExtension(files[i]);

                getmoremodss = getModSource(files[i]);

                if (getmoremodss == null)
                {
                    continue;
                }

                downloadUrls.Add(getmoremodss["BepInExMods"]);
                downloadFiles.Add(getmoremodss["BepInExModsFileName"]);

                downloadUrls.Add(getmoremodss["IngameMods"]);
                downloadFiles.Add(getmoremodss["IngameModsFileName"]);
            }

            download2Files(downloadUrls.ToArray(), downloadFiles.ToArray());
        }
        catch (Exception ex)
        {
        }
    }
    public bool initModSource(string name, string bepInExModsDownloadLink, string ingameModsDownloadLink, string bepInExModsFileName, string ingameModsFileName)
    {
        try
        {
            string mainAppPath = Process.GetCurrentProcess().MainModule.FileName;
            string appDir = Path.GetDirectoryName(mainAppPath);
            string modsSources = Path.Combine(appDir, "ModsSources");

            Directory.CreateDirectory(modsSources);

            string modSource = Path.Combine(modsSources, name + ".json");

            Dictionary<string, string> getmoremodss = new Dictionary<string, string>();

            getmoremodss.Add("IngameMods", ingameModsDownloadLink);
            getmoremodss.Add("BepInExMods", bepInExModsDownloadLink);
            getmoremodss.Add("IngameModsFileName", ingameModsFileName);
            getmoremodss.Add("BepInExModsFileName", bepInExModsFileName);

            File.WriteAllText(modSource, getmoremodss.ToJson());

            return true;
        }
        catch (Exception ex)
        {
            return false;
        }
    }

    public Dictionary<string, string> getModSource(string name)
    {
        try
        {
            string mainAppPath = Process.GetCurrentProcess().MainModule.FileName;
            string appDir = Path.GetDirectoryName(mainAppPath);
            string modsSources = Path.Combine(appDir, "ModsSources");

            Directory.CreateDirectory(modsSources);

            string modSource = Path.Combine(modsSources, name + ".json");

            Dictionary<string, string> getmoremodss = new Dictionary<string, string>();

            if (!File.Exists(modSource))
            {
                return null;
            }

            string allText = File.ReadAllText(modSource);

            Dictionary<string, string> jsonFile = allText.FromJson<Dictionary<string, string>>();

            if (jsonFile == null)
            {
                return null;
            }

            if (jsonFile.TryGetValue("IngameMods", out string ingameModsUrl))
            {
                if (ingameModsUrl == null || ingameModsUrl == string.Empty)
                    return null;
                getmoremodss["IngameMods"] = ingameModsUrl;
            }
            else
            {
                return null;
            }

            if (jsonFile.TryGetValue("BepInExMods", out string bepInExModsUrl))
            {
                if (bepInExModsUrl == null || bepInExModsUrl == string.Empty)
                    return null;
                getmoremodss["BepInExMods"] = bepInExModsUrl;
            }
            else
            {
                return null;
            }

            if (jsonFile.TryGetValue("IngameModsFileName", out string ingameModsFileName))
            {
                if (ingameModsFileName == null || ingameModsFileName == string.Empty)
                    return null;
                getmoremodss["IngameModsFileName"] = ingameModsFileName;
            }
            else
            {
                return null;
            }

            if (jsonFile.TryGetValue("BepInExModsFileName", out string bepInExModsFileName))
            {
                if (bepInExModsFileName == null || bepInExModsFileName == string.Empty)
                    return null;
                getmoremodss["BepInExModsFileName"] = bepInExModsFileName;
            }
            else
            {
                return null;
            }


            return getmoremodss;
        }
        catch (Exception ex)
        {
            return null;
        }
    }
    private string createBackup(bool isIngameMod)
    {
        string mainAppPath = Process.GetCurrentProcess().MainModule.FileName;
        string appDir = Path.GetDirectoryName(mainAppPath);
        string extractDirectory = appDir;
        string backupName = "BepInEx";
        string backupDir = Path.Combine(extractDirectory, backupName);

        string backupDirectoryBepInExDefault = "BepInExMods_Backups";
        string backupDirectoryIngameDefault = "IngameMods_Backups";

        string bepInExModsDownloads = "BepInExMods_Downloads";
        string ingameModsDownloads = "IngameMods_Downloads";

        string backupDirectoryBepInEx = Path.Combine(appDir, backupDirectoryBepInExDefault);
        string backupDirectoryIngame = Path.Combine(appDir, backupDirectoryIngameDefault);

        bepInExModsDownloads = Path.Combine(appDir, bepInExModsDownloads);
        ingameModsDownloads = Path.Combine(appDir, ingameModsDownloads);

        Directory.CreateDirectory(backupDirectoryBepInEx);
        Directory.CreateDirectory(backupDirectoryIngame);
        Directory.CreateDirectory(bepInExModsDownloads);
        Directory.CreateDirectory(ingameModsDownloads);

        if (isIngameMod)
        {
            backupDir = "Assets";
            backupDir = Path.Combine(backupDir, "Mods");
            extractDirectory = Path.Combine(extractDirectory, backupDir);
            backupName = "Assets_Mods";
        }

        string bepinexdir = backupDir;
        string backupFileDefault = "backup_" + backupName + "_" + DateTime.Now.ToString("dd_MM_yyyy_HH_mm_ss") + ".zip";

        string backupFile = Path.Combine(isIngameMod ? backupDirectoryIngame : backupDirectoryBepInEx, backupFileDefault);

        Directory.CreateDirectory(bepinexdir);

        try
        {
            ZipFile.CreateFromDirectory(bepinexdir, backupFile, CompressionLevel.SmallestSize, true);
        }
        catch
        {

        }

        reinitBackups();

        string installedBackupDir = isIngameMod ? backupDirectoryIngameDefault : backupDirectoryBepInExDefault;

        return Path.Combine(installedBackupDir, backupFileDefault);
    }

    private void reinitBackups()
    {
        try
        {
            string mainAppPath = Process.GetCurrentProcess().MainModule.FileName;
            string appDir = Path.GetDirectoryName(mainAppPath);

            string ingameMods = Path.Combine(appDir, "IngameMods_Backups");
            string bepinexMods = Path.Combine(appDir, "BepInExMods_Backups");

            Directory.CreateDirectory(ingameMods);
            Directory.CreateDirectory(bepinexMods);

            string[] bepInExModsBackups = Directory.GetFiles("BepInExMods_Backups");
            string[] ingameModsBackups = Directory.GetFiles("IngameMods_Backups");

            currentBepInExModsBackups = new string[bepInExModsBackups.Length];
            currentIngameModsBackups = new string[ingameModsBackups.Length];

            for (int i = 0; i < bepInExModsBackups.Length; i++)
            {
                currentBepInExModsBackups[i] = bepInExModsBackups[i];
                bepInExModsBackups[i] = Path.GetFileNameWithoutExtension(bepInExModsBackups[i]);
                string[] splits = bepInExModsBackups[i].Split("_");

                string newString = "";

                string day = "";
                string month = "";
                string year = "";
                string hour = "";
                string minute = "";
                string seconds = "";

                int length = splits.Length;
                for (int j = 0; j < splits.Length; j++)
                {
                    switch (splits[j])
                    {
                        case "Assets":
                        case "Mods":
                        case "backup":
                        case "BepInEx":
                            {
                                continue;
                            }
                            break;

                        default:
                            {
                                if (day == string.Empty)
                                {
                                    day = splits[j];
                                }
                                else if (month == string.Empty)
                                {
                                    month = splits[j];
                                }
                                else if (year == string.Empty)
                                {
                                    year = splits[j];
                                }
                                else if (hour == string.Empty)
                                {
                                    hour = splits[j];
                                }
                                else if (minute == string.Empty)
                                {
                                    minute = splits[j];
                                }
                                else if (seconds == string.Empty)
                                {
                                    seconds = splits[j];
                                }
                            }
                            break;
                    }
                }

                newString = hour + ":" + minute + ":" + seconds + " - " + day + "." + month + "." + year;

                bepInExModsBackups[i] = newString;
            }

            for (int i = 0; i < ingameModsBackups.Length; i++)
            {
                currentIngameModsBackups[i] = ingameModsBackups[i];
                ingameModsBackups[i] = Path.GetFileNameWithoutExtension(ingameModsBackups[i]);
                string[] splits = ingameModsBackups[i].Split("_");

                string newString = "";

                int length = splits.Length;
                string day = "";
                string month = "";
                string year = "";
                string hour = "";
                string minute = "";
                string seconds = "";
                for (int j = 0; j < splits.Length; j++)
                {
                    switch (splits[j])
                    {
                        case "Assets":
                        case "Mods":
                        case "backup":
                        case "BepInEx":
                            {
                                continue;
                            }
                            break;

                        default:
                            {
                                if (day == string.Empty)
                                {
                                    day = splits[j];
                                }
                                else if (month == string.Empty)
                                {
                                    month = splits[j];
                                }
                                else if (year == string.Empty)
                                {
                                    year = splits[j];
                                }
                                else if (hour == string.Empty)
                                {
                                    hour = splits[j];
                                }
                                else if (minute == string.Empty)
                                {
                                    minute = splits[j];
                                }
                                else if (seconds == string.Empty)
                                {
                                    seconds = splits[j];
                                }
                            }
                            break;
                    }
                }

                newString = hour + ":" + minute + ":" + seconds + " - " + day + "." + month + "." + year;

                ingameModsBackups[i] = newString;
            }
        }
        catch (Exception ex)
        {
        }
    }
    private void initBackupFile(string backupFileName, int index, bool ingameMod)
    {
        string backupDirectory = ingameMod ? "IngameMods_Backups" : "BepInExMods_Backups";

        try
        {
            string mainAppPath = Process.GetCurrentProcess().MainModule.FileName;
            string appDir = Path.GetDirectoryName(mainAppPath);

            string backupModsDir = Path.Combine(appDir, backupDirectory);

            Directory.CreateDirectory(backupModsDir);

            string modPath = ingameMod ? currentIngameModsBackups[index] : currentBepInExModsBackups[index];

            string extractDirectory = ingameMod ? Path.Combine(appDir, "Assets") : appDir;

            string modDirectory = ingameMod ? Path.Combine(extractDirectory, "Mods") : Path.Combine(extractDirectory, "BepInEx");

            ZipFile.ExtractToDirectory(modPath, extractDirectory, true);
        }
        catch (Exception ex)
        {
        }
    }

    public static void OpenUrl(string url)
    {
        try
        {
            // .NET Core / .NET 5+ safe way
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            };
            Process.Start(psi);
        }
        catch
        {
            // Fallback for older .NET or restricted environments
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Process.Start(new ProcessStartInfo("cmd", $"/c start {url.Replace("&", "^&")}") { CreateNoWindow = true });
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                Process.Start("xdg-open", url);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                Process.Start("open", url);
            }
            else
            {
                return;
            }
        }
    }

    public static bool use_x86_StandaloneVersion = false;
    public static bool use_x64_StandaloneVersion = false;

    static void Main()
    {
        init();

        Console.WriteLine("----------------BitchlandModManager Patcher-------------------------");

        Console.WriteLine("--------------------------------------------------------------------");

        Console.WriteLine("-----In order to exit the application you must --> Press any key <--");

        Console.WriteLine("---------or press on the X from the window--------------------------");

        Console.WriteLine("--------------------------------------------------------------------");

        Console.WriteLine("--------------------------------------------------------------------");

        Console.WriteLine("Please wait, it takes a while to find patch paths");

        string[] paths = getGamePaths();

        if (paths == null)
        {
            return;
        }

        List<string> directories = new List<string>();
        List<string> urls = new List<string>();
        List<string> files = new List<string>();

        for (int i = 0; i < paths.Length; i++) {
                
            string path = paths[i];

            if (path == null) { 
               continue; 
            }

            string directory = Path.GetDirectoryName(path);

            Console.WriteLine($"Found patch path: {directory}");

            string downloadUrl = "https://github.com/wolfitdm/BitchlandModManager/releases/download/1.0.0/BitchlandModManager.zip";
            string downloadFileS = Path.Combine(directory, "BitchlandModManager.zip");

            if (use_x86_StandaloneVersion)
            {
                downloadUrl = "https://github.com/wolfitdm/BitchlandModManager/releases/download/1.0.0/BitchlandModManager_WinX86_Standalone.zip";
                downloadFileS = Path.Combine(directory, "BitchlandModManager_WinX86_Standalone.zip");
            }

            if (use_x64_StandaloneVersion)
            {
                downloadUrl = "https://github.com/wolfitdm/BitchlandModManager/releases/download/1.0.0/BitchlandModManager_WinX64_Standalone.zip";
                downloadFileS = Path.Combine(directory, "BitchlandModManager_WinX64_Standalone.zip");
            }

            directories.Add(directory);
            urls.Add(downloadUrl);
            files.Add(downloadFileS);
        }

        downloadFile(directories.ToArray(), urls.ToArray(), files.ToArray());

        while (backgroundWorker.IsBusy) ;

        Console.ReadKey();
    }
    static string GetParentDir(string path)
    {
        if (path == null)
        {
            return null;
        }

        try
        {
            string parentDir = Directory.GetParent(path).FullName;
            return parentDir;
        }
        catch (Exception ex)
        {
            return null;
        }
    }
    static string[] SearchFiles(string parentDir, string search)
    {
        string[] files = null;

        List<string> paths = new List<string>();

        IEnumerable<string> enumerable = Directory.EnumerateFiles(parentDir, search, new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = true
        });

        foreach (string path in enumerable)
        {
            paths.Add(path);
        }

        files = paths.ToArray();

        return files;
    }

    static string[] getGamePaths()
    {
        string currentDir = Directory.GetCurrentDirectory();
        return getGamePaths(currentDir);
    }
    static string[] getGamePaths(string currentDir)
    {
        if (currentDir == null)
            return null;

        string parentDir = null;
        string[] files = null;

        List<string> filesFounded = new List<string>();

        int trys = 0;
        int maxTrys = 8;

        do
        {
            parentDir = GetParentDir(currentDir);
            
            if (parentDir != null)
                currentDir = parentDir;
            else
                parentDir = currentDir;

            files = SearchFiles(parentDir, "Bitch Land.exe");
            if (files != null && files.Length > 0)
            {
                foreach (string file in files)
                {
                    if (filesFounded.Contains(file))
                        continue;
                    filesFounded.Add(file);
                }
            }
            trys++;
        } while (trys < maxTrys);

        files = filesFounded.ToArray();

        return files;
    }

    static string GetExecutableDirectory()
    {
        return Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
    }
}
