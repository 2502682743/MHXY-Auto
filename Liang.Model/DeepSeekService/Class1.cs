using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DeepSeekService
{
    public class SCNetDeepSeekService
    {
        public static string TestMethod1(string question)
        {
            // 检测 DeepSeekBaseUrl 是否为空
            if (string.IsNullOrWhiteSpace(Liang.Model.APPData.Instance.DeepSeekBaseUrl))
            {
                Console.WriteLine("=== DeepSeekService 调用失败：DeepSeekBaseUrl 为空 ===");
                return "";
            }

            // 从全局应用数据中获取 API Key
            var apiKey = string.IsNullOrWhiteSpace(Liang.Model.APPData.Instance.DeepSeekApiKey) 
                ? "sk-REPLACE_WITH_YOUR_KEY" 
                : Liang.Model.APPData.Instance.DeepSeekApiKey;

            var service = new SCNetDeepSeekService(apiKey);
            var messages = new List<ChatMessage>
            {
                new ChatMessage("system", "你是一个AI游戏助手，我需要直到一些关于梦幻手游中相关的问题，请你为我解答,注意每道题只有一个答案。请直接给出最终答案，不需要解释思考过程或推理步骤。只需提供明确、简洁的结果。"),
                new ChatMessage("user", question)
            };

            // 用于收集所有响应块的列表
            var responseChunks = new List<string>();

            try
            {
                // 使用CancellationTokenSource，可以设置超时或手动取消
                using var cts = new CancellationTokenSource();

                // 遍历流式响应的每一个块
                 foreach (var chunk in service.ChatCompletionSync(
                    model: "deepseek-chat",
                    messages: messages,
                    cancellationToken: cts.Token))
                {
                    responseChunks.Add(chunk);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"=== DeepSeekService 调用异常：{ex.Message} ===");
            }

            // 将所有的块组合成完整的响应
            string fullResponse = ExtractFinalAnswer(string.Join("", responseChunks));

            return fullResponse;
        }


        private static string ExtractFinalAnswer(string fullResponse)
        {
            // 模式1：匹配"</think>"开头的块
            var pattern1 = @"(?s)</think>(.+)";
            // 模式2：匹配末尾的序号答案块（如 1.xxx）
            var pattern2 = @"\d\..+$";

            var match = Regex.Match(fullResponse, pattern1, RegexOptions.Singleline);

            if (!match.Success)
                match = Regex.Match(fullResponse, pattern2, RegexOptions.Multiline);

            return match.Success ? match.Groups[match.Groups.Count > 1 ? 1 : 0].Value.Trim()
                                : fullResponse;
        }

        private string BaseUrl => string.IsNullOrWhiteSpace(Liang.Model.APPData.Instance.DeepSeekBaseUrl) 
            ? "http://127.0.0.1:11434/v1"
            : Liang.Model.APPData.Instance.DeepSeekBaseUrl;
        private readonly string _apiKey;
        private readonly HttpClient _httpClient;

        public SCNetDeepSeekService(string apiKey)
        {
            _apiKey = apiKey;
            _httpClient = new HttpClient();
            _httpClient.Timeout = TimeSpan.FromMinutes(3);
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _apiKey);
            _httpClient.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));
        }

        // 获取支持的模型列表
        public async Task<List<string>> GetAvailableModelsAsync()
        {
            var url = $"{BaseUrl}/models";
            var response = await _httpClient.GetAsync(url);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                throw new Exception($"获取模型失败: {response.StatusCode} - {error}");
            }

            var content = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(content);
            var models = new List<string>();

            foreach (var model in doc.RootElement.GetProperty("data").EnumerateArray())
            {
                models.Add(model.GetProperty("id").GetString());
            }

            return models;
        }

        // 同步对话请求
        public async Task<string> ChatCompletionAsync(
            string model,
            List<ChatMessage> messages,
            bool stream = false,
            int maxTokens = 1024,
            double temperature = 0.7)
        {
            var url = $"{BaseUrl}/chat/completions";
            var requestBody = new
            {
                model,
                messages,
                stream,
                max_tokens = maxTokens,
                temperature
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(url, content);

            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                throw new Exception($"API请求失败: {response.StatusCode} - {error}");
            }

            var responseContent = await response.Content.ReadAsStringAsync();
            return ExtractContentFromResponse(responseContent);
        }

        public List<string> ChatCompletionSync(
      string model,
      List<ChatMessage> messages,
      int maxTokens = 1024,
      double temperature = 0.7,
      CancellationToken cancellationToken = default)
        {
            var url = $"{BaseUrl}/chat/completions";
            var requestBody = new
            {
                model,
                messages,
                stream = true, // 仍然请求流式响应，但我们会同步处理
                max_tokens = maxTokens,
                temperature
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            // 使用同步方式发送请求
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = content
            };

            // 同步发送请求
            using var response = _httpClient.Send(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var error = response.Content.ReadAsStringAsync().Result; // 同步读取错误信息
                throw new Exception($"API请求失败: {response.StatusCode} - {error}");
            }

            // 同步读取响应流
            using var stream = response.Content.ReadAsStream();
            using var reader = new StreamReader(stream);

            var results = new List<string>();

            // 同步读取所有行
            while (!reader.EndOfStream && !cancellationToken.IsCancellationRequested)
            {
                var line = reader.ReadLine();
                if (string.IsNullOrWhiteSpace(line)) continue;

                // 处理SSE格式
                if (line.StartsWith("data: "))
                {
                    var jsonData = line["data: ".Length..].Trim();
                    if (jsonData == "[DONE]") break;

                    // 使用辅助方法解析JSON
                    var contentPiece = ParseContentFromJson(jsonData);
                    if (!string.IsNullOrEmpty(contentPiece))
                    {
                        results.Add(contentPiece);
                    }
                }
            }

            return results;
        }

        // 辅助方法：解析JSON内容
        private string ParseContentFromJson(string jsonData)
        {
            try
            {
                using var doc = JsonDocument.Parse(jsonData);
                if (doc.RootElement.TryGetProperty("choices", out var choices))
                {
                    foreach (var choice in choices.EnumerateArray())
                    {
                        if (choice.TryGetProperty("delta", out var delta) &&
                            delta.TryGetProperty("content", out var contentElement))
                        {
                            return contentElement.GetString() ?? "";
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // 忽略JSON解析错误
            }

            return null;
        }

        // 辅助方法：从响应中提取内容
        private string ExtractContentFromResponse(string jsonResponse)
        {
            using var doc = JsonDocument.Parse(jsonResponse);
            var choices = doc.RootElement.GetProperty("choices");
            var firstChoice = choices[0];
            var message = firstChoice.GetProperty("message");
            return message.GetProperty("content").GetString();
        }
    }

    // 聊天消息模型
    public class ChatMessage
    {
        public string role { get; set; }
        public string content { get; set; }

        public ChatMessage(string role, string content)
        {
            this.role = role;
            this.content = content;
        }
    }
}
