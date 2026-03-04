using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

public class DeepSeekManager : MonoBehaviour
{
    [Header("API Settings")]
    [Tooltip("请在这里填入你的 DeepSeek API Key")]
    public string apiKey = "sk-你的API_KEY";

    // DeepSeek 的官方 API 地址
    private string apiUrl = "https://api.deepseek.com/chat/completions";

    void Start()
    {
        // 测试调用：在游戏开始时发送一条消息
        SendMessageToDeepSeek("你好，请做个简短的自我介绍。");
    }

    /// <summary>
    /// 向 DeepSeek 发送消息
    /// </summary>
    public void SendMessageToDeepSeek(string userMessage)
    {
        StartCoroutine(PostRequest(userMessage));
    }

    private IEnumerator PostRequest(string prompt)
    {
        // 1. 构建请求数据
        DeepSeekRequest requestBody = new DeepSeekRequest
        {
            model = "deepseek-chat", // 也可以换成 deepseek-reasoner (R1模型)
            messages = new List<Message>
            {
                new Message { role = "user", content = prompt }
            },
            temperature = 0.7f
        };

        // 将 C# 对象转为 JSON 字符串
        string jsonBody = JsonUtility.ToJson(requestBody);

        // 2. 配置 UnityWebRequest
        using (UnityWebRequest request = new UnityWebRequest(apiUrl, "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(jsonBody);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();

            // 设置请求头
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + apiKey);

            Debug.Log("正在等待 DeepSeek 回复...");

            // 3. 发送请求并等待响应
            yield return request.SendWebRequest();

            // 4. 处理响应结果
            if (request.result == UnityWebRequest.Result.ConnectionError || request.result == UnityWebRequest.Result.ProtocolError)
            {
                Debug.LogError("API 请求失败: " + request.error);
                Debug.LogError("返回内容: " + request.downloadHandler.text);
            }
            else
            {
                // 解析返回的 JSON
                DeepSeekResponse response = JsonUtility.FromJson<DeepSeekResponse>(request.downloadHandler.text);

                if (response != null && response.choices != null && response.choices.Count > 0)
                {
                    string reply = response.choices[0].message.content;
                    Debug.Log("<b>DeepSeek 回复:</b>\n" + reply);
                }
                else
                {
                    Debug.LogWarning("解析失败或没有返回内容：" + request.downloadHandler.text);
                }
            }
        }
    }
}

// ==========================================
// 用于 JsonUtility 序列化和反序列化的数据类
// ==========================================

[Serializable]
public class DeepSeekRequest
{
    public string model;
    public List<Message> messages;
    public float temperature;
}

[Serializable]
public class Message
{
    public string role;
    public string content;
}

[Serializable]
public class DeepSeekResponse
{
    public List<Choice> choices;
}

[Serializable]
public class Choice
{
    public Message message;
}