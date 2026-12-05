using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

public enum ModelCategory { Walk, Jump, Navigation }

[Serializable]
public sealed class SavedModelEntry
{
    public string id;
    public string name;
    public ModelCategory category;
    public CharacterKind character;
    public LearningMethod navMethod;
    public string summary;
    public string fileName;
    public string savedAt;
    public bool isLegacy;
}

[Serializable]
sealed class SavedModelIndex
{
    public int version = 1;
    public List<SavedModelEntry> entries = new List<SavedModelEntry>();
}

[Serializable]
public sealed class LeaderboardEntry
{
    public string id;
    public string recordName;
    public CharacterKind character;
    public string courseName;
    public float timeSeconds;
    public float distance;
    public int collisions;
    public string jumpSummary;
    public string walkLabel;
    public string jumpLabel;
    public string navLabel;
    public MotorSource walkSource;
    public MotorSource jumpSource;
    public CourseNavMode navMode;
    public SearchMethod courseSearch;
    public LearningMethod courseRecommendedAi;
    public bool hasWalkModel;
    public bool hasJumpModel;
    public bool hasNavModel;
    public string savedAt;
}

[Serializable]
public sealed class LeaderboardSnapshot
{
    public int version = 1;
    public bool hasWalkModel;
    public MotorModel walkModel;
    public bool hasJumpModel;
    public MotorModel jumpModel;
    public bool hasNavModel;
    public NavigationModel navModel;
}

[Serializable]
sealed class LeaderboardFile
{
    public int version = 1;
    public List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
}

/// <summary>
/// 이름 기반 다중 모델 저장/목록/삭제(기존 단일 저장 파일 호환 포함)와
/// 최종 장애물 달리기 상위 5개 리더보드 및 모델 스냅샷 영구 저장을 관리한다.
/// </summary>
public static class ModelLibrary
{
    public const int MaxLeaderboardEntries = 5;
    const string IndexFile = "model-library";
    const string LeaderboardFileName = "course-leaderboard";

    static string RootFolder => Path.Combine(Application.persistentDataPath, "Technyong");

    public static string SanitizeName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        char[] invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder(raw.Length);
        foreach (char c in raw.Trim())
        {
            if (char.IsControl(c) || Array.IndexOf(invalid, c) >= 0) continue;
            sb.Append(c);
        }
        string cleaned = sb.ToString().Trim();
        if (cleaned.Length > 40) cleaned = cleaned.Substring(0, 40).Trim();
        return cleaned;
    }

    static string SafeRelativePath(string relativeName) =>
        Path.Combine(RootFolder, relativeName + ".json");

    static void SaveRelative<T>(string relativeName, T value)
    {
        string path = SafeRelativePath(relativeName);
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonUtility.ToJson(value, true));
        if (File.Exists(path)) File.Delete(path);
        File.Move(tmp, path);
    }

    static T LoadRelative<T>(string relativeName) where T : class
    {
        string path = SafeRelativePath(relativeName);
        if (!File.Exists(path)) return null;
        return JsonUtility.FromJson<T>(File.ReadAllText(path));
    }

    static void DeleteRelative(string relativeName)
    {
        if (string.IsNullOrEmpty(relativeName)) return;
        string path = SafeRelativePath(relativeName);
        if (File.Exists(path)) File.Delete(path);
    }

    static SavedModelIndex LoadIndex()
    {
        try
        {
            var idx = LoadRelative<SavedModelIndex>(IndexFile);
            if (idx != null && idx.entries != null) return idx;
        }
        catch { }
        return new SavedModelIndex();
    }

    static void SaveIndex(SavedModelIndex idx) => SaveRelative(IndexFile, idx);

    public static string LegacyMotorFileName(MotorTask task, CharacterKind ch) =>
        (task == MotorTask.Walk ? "walk-model-" : "jump-model-") + (ch == CharacterKind.Human ? "human" : "technyong");

    public static string SuggestMotorName(MotorTask task, CharacterKind ch)
    {
        string prefix = $"{(ch == CharacterKind.Human ? "사람" : "테크뇽")}_{(task == MotorTask.Walk ? "걷기" : "점프")}";
        var existing = new HashSet<string>(ListMotorModels(task, ch).Select(e => e.name), StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i <= 999; i++)
        {
            string candidate = $"{prefix}_{i:00}";
            if (!existing.Contains(candidate)) return candidate;
        }
        return $"{prefix}_{DateTime.Now:HHmmss}";
    }

    public static string SuggestNavigationName(LearningMethod method, ContinuousMap map)
    {
        string methodLabel = SimulationView.LearningNames[(int)method];
        string mapTag = DescribeCourseName(map, shortTag: true);
        string prefix = $"{methodLabel}_{mapTag}";
        var existing = new HashSet<string>(ListNavigationModels().Select(e => e.name), StringComparer.OrdinalIgnoreCase);
        for (int i = 1; i <= 999; i++)
        {
            string candidate = $"{prefix}_{i:00}";
            if (!existing.Contains(candidate)) return candidate;
        }
        return $"{prefix}_{DateTime.Now:HHmmss}";
    }

    public static string SuggestLeaderboardName(CharacterKind ch, ContinuousMap courseMap, float timeSeconds)
    {
        string chTag = ch == CharacterKind.Human ? "사람" : "테크뇽";
        string mapTag = DescribeCourseName(courseMap, shortTag: true);
        return $"{chTag}_{mapTag}_{timeSeconds.ToString("0.0", CultureInfo.InvariantCulture)}s";
    }

    public static string DescribeCourseName(ContinuousMap map, bool shortTag = false)
    {
        if (map == null) return shortTag ? "코스" : "커스텀 코스";
        string key = map.MapKey();
        string openKey = RunningCourse.MapWithoutHurdles(map).MapKey();
        string c1 = RunningCourse.CreateMap(0).MapKey();
        string c1Open = RunningCourse.MapWithoutHurdles(RunningCourse.CreateMap(0)).MapKey();
        if (key == c1 || openKey == c1Open) return shortTag ? "코스1" : "추천 코스 1 (기본)";

        string c2 = RunningCourse.CreateMap(1).MapKey();
        string c2Open = RunningCourse.MapWithoutHurdles(RunningCourse.CreateMap(1)).MapKey();
        if (key == c2 || openKey == c2Open) return shortTag ? "코스2" : "추천 코스 2 (갈림길)";

        return shortTag ? $"맵{map.Width}x{map.Depth}" : $"커스텀 코스 ({map.Width}×{map.Depth})";
    }

    public static bool ModelNameExists(ModelCategory category, string rawName, CharacterKind? character = null)
    {
        string name = SanitizeName(rawName);
        if (string.IsNullOrEmpty(name)) return false;
        var idx = LoadIndex();
        return idx.entries.Any(e =>
            e.category == category &&
            (!character.HasValue || e.character == character.Value) &&
            string.Equals(e.name, name, StringComparison.OrdinalIgnoreCase));
    }

    public static SavedModelEntry SaveMotorModel(string rawName, MotorTask task, CharacterKind ch,
        MotorModel model, bool overwrite, out string finalName)
    {
        if (model == null) throw new InvalidOperationException("저장할 모델 데이터가 없습니다.");
        string name = SanitizeName(rawName);
        if (string.IsNullOrEmpty(name)) throw new InvalidOperationException("모델 이름을 입력하세요.");

        var category = task == MotorTask.Walk ? ModelCategory.Walk : ModelCategory.Jump;
        var idx = LoadIndex();
        var dup = idx.entries.FirstOrDefault(e =>
            e.category == category && e.character == ch &&
            string.Equals(e.name, name, StringComparison.OrdinalIgnoreCase));

        if (dup != null && !overwrite)
        {
            name = MakeUniqueName(name, idx.entries.Where(e => e.category == category && e.character == ch).Select(e => e.name));
            dup = null;
        }

        string id = dup != null ? dup.id : $"{(task == MotorTask.Walk ? "walk" : "jump")}_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N").Substring(0, 6)}";
        string fileName = dup != null ? dup.fileName : Path.Combine("models", id);
        string summary = $"{(ch == CharacterKind.Human ? "사람" : "테크뇽")} · {model.completedPairs}쌍 갱신";
        string now = DateTime.Now.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);

        SaveRelative(fileName, model);
        // 기존 단일 파일 호환성 유지
        DataFiles.Save(LegacyMotorFileName(task, ch), model);

        if (dup != null)
        {
            dup.summary = summary;
            dup.savedAt = now;
            idx.entries.Remove(dup);
            idx.entries.Insert(0, dup);
            SaveIndex(idx);
            finalName = dup.name;
            return dup;
        }

        var entry = new SavedModelEntry
        {
            id = id,
            name = name,
            category = category,
            character = ch,
            summary = summary,
            fileName = fileName,
            savedAt = now,
            isLegacy = false
        };
        idx.entries.Insert(0, entry);
        SaveIndex(idx);
        finalName = name;
        return entry;
    }

    public static SavedModelEntry SaveNavigationModel(string rawName, NavigationModel model,
        ContinuousMap map, bool overwrite, out string finalName)
    {
        if (model == null) throw new InvalidOperationException("저장할 길찾기 모델이 없습니다.");
        model.Validate();
        string name = SanitizeName(rawName);
        if (string.IsNullOrEmpty(name)) throw new InvalidOperationException("모델 이름을 입력하세요.");

        var idx = LoadIndex();
        var dup = idx.entries.FirstOrDefault(e =>
            e.category == ModelCategory.Navigation &&
            string.Equals(e.name, name, StringComparison.OrdinalIgnoreCase));

        if (dup != null && !overwrite)
        {
            name = MakeUniqueName(name, idx.entries.Where(e => e.category == ModelCategory.Navigation).Select(e => e.name));
            dup = null;
        }

        string id = dup != null ? dup.id : $"nav_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N").Substring(0, 6)}";
        string fileName = dup != null ? dup.fileName : Path.Combine("models", id);
        string summary = $"{SimulationView.LearningNames[(int)model.method]} · {DescribeCourseName(map, shortTag: true)}";
        string now = DateTime.Now.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);

        SaveRelative(fileName, model);
        // 기존 단일 파일 호환성 유지
        DataFiles.Save("navigation-model", model);

        if (dup != null)
        {
            dup.navMethod = model.method;
            dup.summary = summary;
            dup.savedAt = now;
            idx.entries.Remove(dup);
            idx.entries.Insert(0, dup);
            SaveIndex(idx);
            finalName = dup.name;
            return dup;
        }

        var entry = new SavedModelEntry
        {
            id = id,
            name = name,
            category = ModelCategory.Navigation,
            navMethod = model.method,
            summary = summary,
            fileName = fileName,
            savedAt = now,
            isLegacy = false
        };
        idx.entries.Insert(0, entry);
        SaveIndex(idx);
        finalName = name;
        return entry;
    }

    static string MakeUniqueName(string baseName, IEnumerable<string> existingNames)
    {
        var set = new HashSet<string>(existingNames, StringComparer.OrdinalIgnoreCase);
        for (int i = 2; i <= 999; i++)
        {
            string candidate = $"{baseName}_{i}";
            if (!set.Contains(candidate)) return candidate;
        }
        return $"{baseName}_{DateTime.Now:HHmmss}";
    }

    public static List<SavedModelEntry> ListMotorModels(MotorTask task, CharacterKind ch)
    {
        var category = task == MotorTask.Walk ? ModelCategory.Walk : ModelCategory.Jump;
        var idx = LoadIndex();
        var list = new List<SavedModelEntry>();
        bool dirty = false;

        for (int i = idx.entries.Count - 1; i >= 0; i--)
        {
            var e = idx.entries[i];
            if (!File.Exists(SafeRelativePath(e.fileName)))
            {
                idx.entries.RemoveAt(i);
                dirty = true;
            }
        }
        if (dirty) SaveIndex(idx);

        foreach (var e in idx.entries)
            if (e.category == category && e.character == ch)
                list.Add(e);

        // 기존 단일 파일이 남아 있고 목록이 비어 있거나 별도 레거시 파일이 존재하는 경우 호환 항목 추가
        string legacyFile = LegacyMotorFileName(task, ch);
        if (list.Count == 0 && File.Exists(SafeRelativePath(legacyFile)))
        {
            try
            {
                var legacy = LoadRelative<MotorModel>(legacyFile);
                if (legacy != null && legacy.Compatible(task, ch))
                {
                    list.Add(new SavedModelEntry
                    {
                        id = "legacy_" + legacyFile,
                        name = $"기본 저장 {(task == MotorTask.Walk ? "걷기" : "점프")} 모델",
                        category = category,
                        character = ch,
                        summary = $"{(ch == CharacterKind.Human ? "사람" : "테크뇽")} · {legacy.completedPairs}쌍 (기존 저장)",
                        fileName = legacyFile,
                        savedAt = "",
                        isLegacy = true
                    });
                }
            }
            catch { }
        }
        return list;
    }

    public static List<SavedModelEntry> ListNavigationModels()
    {
        var idx = LoadIndex();
        var list = new List<SavedModelEntry>();
        bool dirty = false;

        for (int i = idx.entries.Count - 1; i >= 0; i--)
        {
            var e = idx.entries[i];
            if (!File.Exists(SafeRelativePath(e.fileName)))
            {
                idx.entries.RemoveAt(i);
                dirty = true;
            }
        }
        if (dirty) SaveIndex(idx);

        foreach (var e in idx.entries)
            if (e.category == ModelCategory.Navigation)
                list.Add(e);

        if (list.Count == 0 && File.Exists(SafeRelativePath("navigation-model")))
        {
            try
            {
                var legacy = LoadRelative<NavigationModel>("navigation-model");
                if (legacy != null)
                {
                    legacy.Validate();
                    list.Add(new SavedModelEntry
                    {
                        id = "legacy_navigation",
                        name = "기본 저장 길찾기 AI",
                        category = ModelCategory.Navigation,
                        navMethod = legacy.method,
                        summary = $"{SimulationView.LearningNames[(int)legacy.method]} (기존 저장)",
                        fileName = "navigation-model",
                        savedAt = "",
                        isLegacy = true
                    });
                }
            }
            catch { }
        }
        return list;
    }

    public static MotorModel LoadMotorModel(SavedModelEntry entry, MotorTask expectedTask, CharacterKind expectedChar)
    {
        if (entry == null) throw new InvalidDataException("선택된 모델 항목이 없습니다.");
        var model = LoadRelative<MotorModel>(entry.fileName);
        if (model == null || !model.Compatible(expectedTask, expectedChar))
            throw new InvalidDataException("저장된 모델이 현재 캐릭터 또는 과제와 호환되지 않습니다.");
        return model;
    }

    public static NavigationModel LoadNavigationModel(SavedModelEntry entry)
    {
        if (entry == null) throw new InvalidDataException("선택된 모델 항목이 없습니다.");
        var model = LoadRelative<NavigationModel>(entry.fileName);
        if (model == null) throw new InvalidDataException("길찾기 모델 파일을 읽을 수 없습니다.");
        model.Validate();
        return model;
    }

    public static bool DeleteModelEntry(SavedModelEntry entry)
    {
        if (entry == null) return false;
        DeleteRelative(entry.fileName);
        if (!entry.isLegacy)
        {
            var idx = LoadIndex();
            idx.entries.RemoveAll(e => e.id == entry.id);
            SaveIndex(idx);

            // 삭제 후 남은 최신 모델이 있으면 단일 호환 파일도 동기화하고, 없으면 함께 정리한다.
            if (entry.category == ModelCategory.Navigation)
            {
                var nextNav = idx.entries.FirstOrDefault(e => e.category == ModelCategory.Navigation);
                if (nextNav == null)
                    DeleteRelative("navigation-model");
                else
                {
                    try
                    {
                        var remaining = LoadNavigationModel(nextNav);
                        DataFiles.Save("navigation-model", remaining);
                    }
                    catch { DeleteRelative("navigation-model"); }
                }
            }
            else
            {
                MotorTask t = entry.category == ModelCategory.Walk ? MotorTask.Walk : MotorTask.Jump;
                string legacyName = LegacyMotorFileName(t, entry.character);
                var nextMotor = idx.entries.FirstOrDefault(e => e.category == entry.category && e.character == entry.character);
                if (nextMotor == null)
                    DeleteRelative(legacyName);
                else
                {
                    try
                    {
                        var remaining = LoadMotorModel(nextMotor, t, entry.character);
                        DataFiles.Save(legacyName, remaining);
                    }
                    catch { DeleteRelative(legacyName); }
                }
            }
        }
        return true;
    }

    // ==================== 최종 트랙 리더보드 (최대 5개) ====================

    static LeaderboardFile LoadLeaderboardFile()
    {
        try
        {
            var file = LoadRelative<LeaderboardFile>(LeaderboardFileName);
            if (file != null && file.entries != null) return file;
        }
        catch { }
        return new LeaderboardFile();
    }

    static void SaveLeaderboardFile(LeaderboardFile file) => SaveRelative(LeaderboardFileName, file);

    static string SnapshotFileFor(string id) => Path.Combine("leaderboard", id);

    public static List<LeaderboardEntry> ListLeaderboard()
    {
        var file = LoadLeaderboardFile();
        SortLeaderboard(file.entries);
        return file.entries.Take(MaxLeaderboardEntries).ToList();
    }

    static void SortLeaderboard(List<LeaderboardEntry> entries)
    {
        entries.Sort((a, b) =>
        {
            int t = a.timeSeconds.CompareTo(b.timeSeconds);
            if (t != 0) return t;
            int c = a.collisions.CompareTo(b.collisions);
            if (c != 0) return c;
            return a.distance.CompareTo(b.distance);
        });
    }

    public static bool SaveLeaderboardEntry(string rawName, LeaderboardEntry entry, LeaderboardSnapshot snapshot,
        out int rank, out string message)
    {
        string name = SanitizeName(rawName);
        if (string.IsNullOrEmpty(name))
        {
            rank = -1;
            message = "기록 이름을 입력하세요.";
            return false;
        }

        entry.id = $"lb_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N").Substring(0, 6)}";
        entry.recordName = name;
        entry.savedAt = DateTime.Now.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);

        var file = LoadLeaderboardFile();
        file.entries.Add(entry);
        SortLeaderboard(file.entries);

        // 상위 5개만 유지하고 밀려난 항목의 스냅샷은 정리한다.
        bool madeTop5 = false;
        for (int i = 0; i < file.entries.Count; i++)
        {
            if (i < MaxLeaderboardEntries && file.entries[i].id == entry.id)
                madeTop5 = true;
        }

        if (!madeTop5)
        {
            rank = -1;
            message = $"현재 상위 {MaxLeaderboardEntries}위 기록보다 느려 리더보드에 등록되지 않았습니다.";
            return false;
        }

        if (snapshot != null)
            SaveRelative(SnapshotFileFor(entry.id), snapshot);

        while (file.entries.Count > MaxLeaderboardEntries)
        {
            var dropped = file.entries[file.entries.Count - 1];
            file.entries.RemoveAt(file.entries.Count - 1);
            DeleteRelative(SnapshotFileFor(dropped.id));
        }

        SaveLeaderboardFile(file);
        rank = file.entries.FindIndex(e => e.id == entry.id) + 1;
        message = $"리더보드 {rank}위로 등록했습니다. ({name})";
        return true;
    }

    public static LeaderboardSnapshot LoadLeaderboardSnapshot(string entryId)
    {
        if (string.IsNullOrEmpty(entryId)) return null;
        try { return LoadRelative<LeaderboardSnapshot>(SnapshotFileFor(entryId)); }
        catch { return null; }
    }

    public static bool DeleteLeaderboardEntry(string entryId)
    {
        if (string.IsNullOrEmpty(entryId)) return false;
        var file = LoadLeaderboardFile();
        int removed = file.entries.RemoveAll(e => e.id == entryId);
        if (removed > 0)
        {
            SaveLeaderboardFile(file);
            DeleteRelative(SnapshotFileFor(entryId));
            return true;
        }
        return false;
    }
}
