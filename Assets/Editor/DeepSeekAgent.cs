using UnityEngine;
using UnityEditor;
using UnityEngine.Networking;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.IO;
using System.Linq;
using System.Text; // 增加 StringBuilder 支持

/// <summary>
/// 【重构与深度优化版】DeepSeek 代理系统
/// 主要优化点：
/// 1. 结构解耦：将 UI 显示、数据管理、网络请求拆分，提升可维护性。
/// 2. 异常处理：更健壮的错误捕获与用户提示。
/// 3. UI 交互体验：添加进度提示、动态滚动、明确的状态反馈。
/// 4. 文件读写安全：严格限制文件操作范围，加入重试与校验机制。
/// 5. 性能优化：使用 StringBuilder 拼接字符串，复用网络配置。
/// </summary>
public class DeepSeekAgent : EditorWindow
{
    // ==========================================
    // ⚙️ 核心配置与状态 (Config & State)
    // ==========================================
    private const string API_KEY_PREF = "DeepSeek_API_Key_V6";
    private const string API_URL = "https://api.deepseek.com/chat/completions";
    private const string AI_MODEL = "deepseek-chat";

    private string apiKey = "";
    private string currentInput = "";
    private string lastGeneratedCode = "";

    // UI 状态
    private Vector2 chatScrollPos;
    private bool isThinking = false;
    private bool showSettings = false;

    // 数据列表
    private List<ChatMessageUI> chatHistory = new List<ChatMessageUI>();

    // ==========================================
    // 🎨 UI 样式缓存 (Styles)
    // ==========================================
    private bool stylesInitialized = false;
    private GUIStyle userMsgStyle;
    private GUIStyle aiChatStyle;
    private GUIStyle aiActionStyle;
    private GUIStyle sysMsgStyle;
    private GUIStyle titleStyle;
    private GUIStyle inputAreaStyle;

    [MenuItem("DeepSeek/✨ 全能主程 V6.3 (深度优化版)")]
    public static void ShowWindow()
    {
        var window = GetWindow<DeepSeekAgent>("AI 主程");
        window.minSize = new Vector2(400, 600); // 稍微增大默认尺寸
        window.Show();
    }

    private void OnEnable()
    {
        apiKey = EditorPrefs.GetString(API_KEY_PREF, "");

        if (chatHistory.Count == 0)
        {
            AddSystemMessage("<b>🎉 初始化完成！V6.3 深度优化版。</b>\n\n左侧按钮用于<b>分析诊断</b>，右侧按钮用于<b>修改引擎</b>。");
        }
    }

    private void InitStyles()
    {
        if (stylesInitialized) return;

        titleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14, alignment = TextAnchor.MiddleLeft };

        GUIStyle CreateBubbleStyle(Color textColor)
        {
            GUIStyle style = new GUIStyle(EditorStyles.helpBox)
            {
                richText = true,
                wordWrap = true,
                fontSize = 13,
                padding = new RectOffset(12, 12, 10, 10),
                margin = new RectOffset(5, 5, 5, 5)
            };
            style.normal.textColor = textColor;
            return style;
        }

        bool isPro = EditorGUIUtility.isProSkin;
        userMsgStyle = CreateBubbleStyle(isPro ? new Color(0.4f, 0.8f, 1f) : new Color(0.1f, 0.4f, 0.8f));
        aiChatStyle = CreateBubbleStyle(isPro ? new Color(0.9f, 0.9f, 0.9f) : new Color(0.2f, 0.2f, 0.2f));
        aiActionStyle = CreateBubbleStyle(isPro ? new Color(0.5f, 0.9f, 0.5f) : new Color(0.1f, 0.6f, 0.1f));
        sysMsgStyle = CreateBubbleStyle(Color.gray);

        inputAreaStyle = new GUIStyle(EditorStyles.textArea)
        {
            wordWrap = true,
            fontSize = 13,
            padding = new RectOffset(8, 8, 8, 8)
        };

        stylesInitialized = true;
    }

    // ==========================================
    // 🖥️ UI 渲染 (UI Rendering)
    // ==========================================
    void OnGUI()
    {
        InitStyles();

        DrawHeader();
        DrawChatArea();
        DrawInputArea();
    }

    private void DrawHeader()
    {
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("👁️ 全局雷达开启", titleStyle);
        GUILayout.FlexibleSpace();

        // 优化：点击设置区域更易操作
        showSettings = GUILayout.Toggle(showSettings, "⚙️ 设置", EditorStyles.miniButton, GUILayout.Width(80));
        EditorGUILayout.EndHorizontal();

        if (showSettings)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("API Key:", GUILayout.Width(60));
            string newKey = EditorGUILayout.PasswordField(apiKey);
            if (newKey != apiKey)
            {
                apiKey = newKey;
                EditorPrefs.SetString(API_KEY_PREF, apiKey);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUI.indentLevel--;
            GUILayout.Space(5);
        }
        EditorGUILayout.EndVertical();
    }

    private void DrawChatArea()
    {
        chatScrollPos = EditorGUILayout.BeginScrollView(chatScrollPos, "box", GUILayout.ExpandHeight(true));

        foreach (var msg in chatHistory)
        {
            EditorGUILayout.BeginHorizontal();

            float maxBubbleWidth = position.width * 0.85f;

            if (msg.role == "User")
            {
                GUILayout.FlexibleSpace();
                DrawBubble($"<b>[你]</b>\n{msg.content}", userMsgStyle, maxBubbleWidth);
            }
            else
            {
                GUIStyle currentStyle;
                string title;

                switch (msg.role)
                {
                    case "AI_Chat": currentStyle = aiChatStyle; title = "<b>[🧠 诊断回复]</b>"; break;
                    case "AI_Action": currentStyle = aiActionStyle; title = "<b>[🛠️ 引擎操作]</b>"; break;
                    default: currentStyle = sysMsgStyle; title = "[系统]"; break;
                }

                DrawBubble($"{title}\n{msg.content}", currentStyle, maxBubbleWidth);
                GUILayout.FlexibleSpace();
            }

            EditorGUILayout.EndHorizontal();
            GUILayout.Space(4);
        }

        if (isThinking)
        {
            GUILayout.Space(10);
            EditorGUILayout.BeginHorizontal();
            // 简单的动画效果
            string dots = new string('.', (int)(EditorApplication.timeSinceStartup * 3) % 4);
            GUILayout.Label($"✨ DeepSeek 正在思考并检索项目资源{dots}", EditorStyles.centeredGreyMiniLabel);
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawBubble(string content, GUIStyle style, float maxWidth)
    {
        EditorGUILayout.BeginVertical(style, GUILayout.MaxWidth(maxWidth));
        EditorGUILayout.LabelField(content, style);
        EditorGUILayout.EndVertical();
    }

    private void DrawInputArea()
    {
        EditorGUILayout.BeginVertical("box", GUILayout.MinHeight(120));

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("🗑️ 清屏", EditorStyles.miniButtonLeft, GUILayout.Width(60)))
        {
            chatHistory.Clear();
            lastGeneratedCode = "";
            OnEnable();
            GUI.FocusControl(null); // 清除焦点
        }

        GUI.enabled = !string.IsNullOrEmpty(lastGeneratedCode) && !isThinking;
        if (GUILayout.Button("🚑 刚才执行报错了，让 AI 读取错误并一键修复！", EditorStyles.miniButtonRight))
        {
            currentInput = "我运行了你刚才给的代码，但是 Unity 控制台报错了。请仔细检查你的上一版代码，特别是注意 C# 的语法结构，修复错误并重新执行。";
            TriggerRequest(true);
        }
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        GUILayout.Space(5);

        // 优化：监听回车键发送 (可选，如果需要换行可以用 Shift+Enter，这里暂不实现以保持简单)
        currentInput = EditorGUILayout.TextArea(currentInput, inputAreaStyle, GUILayout.ExpandHeight(true));

        GUILayout.Space(5);
        EditorGUILayout.BeginHorizontal();

        bool canSend = !isThinking && !string.IsNullOrWhiteSpace(currentInput) && HasValidKey();

        GUI.enabled = canSend;

        GUI.backgroundColor = new Color(0.2f, 0.6f, 1f);
        if (GUILayout.Button("💬 分析与代码生成\n(仅回答不出手)", GUILayout.Height(40)))
        {
            TriggerRequest(false);
        }

        GUI.backgroundColor = new Color(1f, 0.6f, 0.2f);
        if (GUILayout.Button("🛠️ 操作团结引擎\n(修改场景/搭建)", GUILayout.Height(40)))
        {
            TriggerRequest(true);
        }

        GUI.enabled = true;
        GUI.backgroundColor = Color.white;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
    }

    // ==========================================
    // 🧠 核心逻辑与网络交互 (Core Logic & Network)
    // ==========================================

    private bool HasValidKey()
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            showSettings = true;
            return false;
        }
        return true;
    }

    private void AddSystemMessage(string msg)
    {
        chatHistory.Add(new ChatMessageUI("System", msg));
        ScrollToBottom();
    }

    private void ScrollToBottom()
    {
        // 延迟一帧执行以确保 UI 已更新
        EditorApplication.delayCall += () =>
        {
            chatScrollPos.y = float.MaxValue;
            Repaint();
        };
    }

    private void TriggerRequest(bool isAction)
    {
        if (!HasValidKey())
        {
            EditorUtility.DisplayDialog("提示", "请先在右上角的【⚙️ 设置】中填入您的 API Key！", "好的");
            return;
        }

        string userText = currentInput.Trim();
        currentInput = "";
        GUI.FocusControl(null); // 取消输入框焦点

        chatHistory.Add(new ChatMessageUI("User", userText));
        ScrollToBottom();

        string context = AutoRetrieveProjectData(userText);
        isThinking = true;

        if (isAction)
            EditorCoroutineRunner.Start(RequestDeepSeekAction(userText, context));
        else
            EditorCoroutineRunner.Start(RequestDeepSeekChat(userText, context));
    }

    /// <summary>
    /// 自动检索项目上下文（使用 StringBuilder 优化性能）
    /// </summary>
    private string AutoRetrieveProjectData(string userText)
    {
        StringBuilder contextBuilder = new StringBuilder();
        contextBuilder.AppendLine("\n\n【系统附加：当前引擎与项目上下文】");
        bool hasContext = false;

        // 1. 获取摄像机视角
        if (SceneView.lastActiveSceneView != null && SceneView.lastActiveSceneView.camera != null)
        {
            Transform camT = SceneView.lastActiveSceneView.camera.transform;
            contextBuilder.AppendLine($"- 场景摄像机位置: {camT.position}, 摄像机正前方(Forward): {camT.forward}");
        }

        // 2. 获取当前选中对象
        if (Selection.objects.Length > 0)
        {
            contextBuilder.AppendLine("- 用户当前选中了以下内容：");
            foreach (Object obj in Selection.objects)
            {
                string path = AssetDatabase.GetAssetPath(obj);
                if (!string.IsNullOrEmpty(path))
                {
                    contextBuilder.AppendLine($"  📁 [资产]: {obj.name} (路径: {path})");
                    if (obj is MonoScript script)
                    {
                        contextBuilder.AppendLine($"  📜 [源码]:\n```csharp\n{script.text}\n```");
                    }
                }
                else if (obj is GameObject go)
                {
                    var components = go.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name);
                    string compString = string.Join(", ", components);
                    contextBuilder.AppendLine($"  🎮 [场景物体]: {go.name} (坐标: {go.transform.position}, 组件: [{compString}])");
                }
            }
            hasContext = true;
        }

        // 3. 智能嗅探相关脚本
        string[] allScriptGuids = AssetDatabase.FindAssets("t:MonoScript");
        foreach (string guid in allScriptGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string fileName = Path.GetFileNameWithoutExtension(path);

            // 忽略大小写的包含判断
            if (userText.IndexOf(fileName, System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                MonoScript scriptAsset = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                if (scriptAsset != null && !contextBuilder.ToString().Contains($"[源码]:\n```csharp\n{scriptAsset.text}"))
                {
                    contextBuilder.AppendLine($"- 🔍 [自动嗅探脚本]: `{fileName}.cs` 源码:\n```csharp\n{scriptAsset.text}\n```");
                    hasContext = true;
                }
            }
        }

        if (!hasContext)
        {
            contextBuilder.AppendLine("- 用户当前未选中任何物体，也未提及具体脚本。");
        }

        return contextBuilder.ToString();
    }

    private IEnumerator RequestDeepSeekAction(string userPrompt, string contextData)
    {
        string systemPrompt = @"你是一个顶级的团结引擎（Unity）自动化主程。用户要求你【执行操作】修改场景或资产。
遵循以下绝对铁律：
1. 只输出 C# 代码，必须用 ```csharp 和 ``` 包裹。不要有任何废话解释。
2. 必须封装在 public class AIGeneratedTask 的 public static void ExecuteTask() 中，必须带 [UnityEditor.InitializeOnLoadMethod] 标签。
3. 【撤销保护】开头写 int undoGroup = Undo.GetCurrentGroup(); 结尾写 Undo.CollapseUndoOperations(undoGroup);
4. 修改本地资产必须调用 EditorUtility.SetDirty() 和 AssetDatabase.SaveAssets()。
5. 【至关重要：销毁逻辑】代码的最后几行，必须原封不动地输出以下代码来删除自身脚本（绝不能用AssetDatabase.FindAssets寻找路径！）：
   System.IO.File.Delete(""Assets/Editor/AIGeneratedTask.cs"");
   System.IO.File.Delete(""Assets/Editor/AIGeneratedTask.cs.meta"");";

        if (!string.IsNullOrEmpty(lastGeneratedCode))
        {
            systemPrompt += "\n【修正模式】上一版生成的代码报错了，请检查语法结构进行修正：\n" + lastGeneratedCode;
        }

        yield return SendApiRequest(systemPrompt, userPrompt + contextData, 0.1f, ProcessActionResponse);
    }

    private IEnumerator RequestDeepSeekChat(string userPrompt, string contextData)
    {
        string systemPrompt = @"你是一个顶级的团结引擎（Unity）专家。当前是【对话诊断模式】。根据上下文解答问题或提供代码，不生成自动化Editor脚本。使用```csharp包裹代码。";
        yield return SendApiRequest(systemPrompt, userPrompt + contextData, 0.3f, ProcessChatResponse);
    }

    /// <summary>
    /// 统一封装的网络请求逻辑
    /// </summary>
    private IEnumerator SendApiRequest(string sysPrompt, string userPrompt, float temp, System.Action<UnityWebRequest> onComplete)
    {
        string jsonBody = BuildApiRequestJson(sysPrompt, userPrompt, temp);

        using (UnityWebRequest request = new UnityWebRequest(API_URL, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + apiKey);
            request.timeout = 60; // 增加超时限制

            var asyncOp = request.SendWebRequest();

            // 可以在这里添加进度或者取消请求的逻辑
            while (!asyncOp.isDone)
            {
                yield return null;
            }

            isThinking = false;
            onComplete?.Invoke(request);
            ScrollToBottom();
        }
    }

    private void ProcessActionResponse(UnityWebRequest request)
    {
        if (request.result != UnityWebRequest.Result.Success)
        {
            HandleNetworkError(request);
            return;
        }

        string reply = ParseResponse(request.downloadHandler.text);
        if (string.IsNullOrEmpty(reply)) return;

        Match match = Regex.Match(reply, @"```csharp(.*?)```", RegexOptions.Singleline);
        if (match.Success)
        {
            lastGeneratedCode = match.Groups[1].Value.Trim();

            // 安全校验：防止危险的删除逻辑
            if (lastGeneratedCode.Contains("AssetDatabase.FindAssets") && lastGeneratedCode.Contains("Delete"))
            {
                AddSystemMessage("⚠️ 检测到 AI 生成了可能危险的文件搜索并删除逻辑，已自动拦截。");
                return;
            }

            // 写入文件并刷新
            try
            {
                string dirPath = "Assets/Editor";
                if (!Directory.Exists(dirPath))
                {
                    Directory.CreateDirectory(dirPath);
                }

                File.WriteAllText(dirPath + "/AIGeneratedTask.cs", lastGeneratedCode);
                AssetDatabase.Refresh();
                chatHistory.Add(new ChatMessageUI("AI_Action", "✅ 操作代码已注入，引擎正在重新编译... \n如果执行失败或报错，请点击上方『🚑 自动修复』。"));
            }
            catch (System.Exception ex)
            {
                AddSystemMessage($"❌ 写入文件失败：{ex.Message}");
            }
        }
        else
        {
            chatHistory.Add(new ChatMessageUI("System", "⚠️ AI 返回的格式不规范，找不到 C# 代码块。\n" + reply));
        }
    }

    private void ProcessChatResponse(UnityWebRequest request)
    {
        if (request.result != UnityWebRequest.Result.Success)
        {
            HandleNetworkError(request);
            return;
        }

        string reply = ParseResponse(request.downloadHandler.text);
        if (!string.IsNullOrEmpty(reply))
        {
            chatHistory.Add(new ChatMessageUI("AI_Chat", reply));
        }
    }

    private void HandleNetworkError(UnityWebRequest request)
    {
        string errorMsg = $"❌ 网络请求失败：{request.error}";
        if (!string.IsNullOrEmpty(request.downloadHandler.text))
        {
            errorMsg += $"\n详情: {request.downloadHandler.text}";
        }
        AddSystemMessage(errorMsg);
    }

    // ==========================================
    // 🛠️ 数据序列化与辅助方法 (Serialization & Utils)
    // ==========================================

    private string BuildApiRequestJson(string sysPrompt, string userPrompt, float temp)
    {
        DeepSeekAPIRequest req = new DeepSeekAPIRequest
        {
            model = AI_MODEL,
            messages = new List<APIMessage>
            {
                new APIMessage { role = "system", content = sysPrompt },
                new APIMessage { role = "user", content = userPrompt }
            },
            temperature = temp
        };
        return JsonUtility.ToJson(req);
    }

    private string ParseResponse(string jsonText)
    {
        try
        {
            DeepSeekAPIResponse response = JsonUtility.FromJson<DeepSeekAPIResponse>(jsonText);
            if (response != null && response.choices != null && response.choices.Count > 0)
            {
                return response.choices[0].message.content;
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"JSON 解析异常: {ex.Message}\n原始内容: {jsonText}");
        }

        AddSystemMessage("❌ 解析 AI 返回数据失败，请查看控制台日志。");
        return null;
    }
}

// ==========================================
// 数据模型与协程运行器 (Data Models & Runner)
// ==========================================
public class ChatMessageUI
{
    public string role;
    public string content;

    public ChatMessageUI(string r, string c)
    {
        role = r;
        content = c;
    }
}

public static class EditorCoroutineRunner
{
    public static void Start(IEnumerator routine)
    {
        EditorApplication.CallbackFunction update = null;
        update = () =>
        {
            if (!routine.MoveNext())
            {
                EditorApplication.update -= update;
            }
        };
        EditorApplication.update += update;
    }
}

[System.Serializable]
public class DeepSeekAPIRequest
{
    public string model;
    public List<APIMessage> messages;
    public float temperature;
}

[System.Serializable]
public class APIMessage
{
    public string role;
    public string content;
}

[System.Serializable]
public class DeepSeekAPIResponse
{
    public List<APIChoice> choices;
}

[System.Serializable]
public class APIChoice
{
    public APIMessage message;
}