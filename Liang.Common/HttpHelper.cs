using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Common
{
    public static class HttpHelper
    {
        //static readonly string API_URL = "http://localhost:5556/";
        static readonly string API_URL = "http://lcoder.fun:5556/";

        private static readonly HttpClient _httpClient = new HttpClient();

        /// <summary>
        /// 设置默认请求头
        /// </summary>
        /// <param name="name">头名称</param>
        /// <param name="value">头值</param>
        public static void SetDefaultHeader(string name, string value)
        {
            if (_httpClient.DefaultRequestHeaders.Contains(name))
            {
                _httpClient.DefaultRequestHeaders.Remove(name);
            }
            _httpClient.DefaultRequestHeaders.Add(name, value);
        }

        /// <summary>
        /// 发送GET请求（自动编码URL参数）
        /// </summary>
        public static async Task<string> GetAsync(string url, Dictionary<string, string> parameters = null)
        {
            try
            {
                // 构建查询字符串
                if (parameters != null && parameters.Count > 0)
                {
                    var queryString = string.Join("&", parameters
                        .Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value)}"));

                    url = url.Contains("?")
                        ? $"{url}&{queryString}"
                        : $"{url}?{queryString}";
                }

                HttpResponseMessage response = await _httpClient.GetAsync(API_URL + url);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsStringAsync();
            }
            catch (HttpRequestException ex)
            {
                throw new Exception($"GET请求失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 发送GET请求并反序列化为指定类型
        /// </summary>
        /// <typeparam name="T">返回类型</typeparam>
        /// <param name="url">请求地址</param>
        /// <returns>反序列化后的对象</returns>
        public static async Task<T> GetAsync<T>(string url)
        {
            string response = await GetAsync(API_URL + url);
            return JsonConvert.DeserializeObject<T>(response);
        }

        /// <summary>
        /// 发送POST请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="data">请求数据</param>
        /// <param name="contentType">内容类型</param>
        /// <returns>响应字符串</returns>
        public static async Task<string> PostAsync(string url, object data, string contentType = "application/json")
        {
            try
            {
                string json = JsonConvert.SerializeObject(data);
                var content = new StringContent(json, Encoding.UTF8, contentType);
                HttpResponseMessage response = await _httpClient.PostAsync(API_URL + url, content);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsStringAsync();
            }
            catch (HttpRequestException ex)
            {
                throw new Exception($"POST请求失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 发送POST请求并反序列化为指定类型
        /// </summary>
        /// <typeparam name="T">返回类型</typeparam>
        /// <param name="url">请求地址</param>
        /// <param name="data">请求数据</param>
        /// <param name="contentType">内容类型</param>
        /// <returns>反序列化后的对象</returns>
        public static async Task<T> PostAsync<T>(string url, object data, string contentType = "application/json")
        {
            string response = await PostAsync(API_URL + url, data, contentType);
            return JsonConvert.DeserializeObject<T>(response);
        }

        /// <summary>
        /// 发送PUT请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <param name="data">请求数据</param>
        /// <param name="contentType">内容类型</param>
        /// <returns>响应字符串</returns>
        public static async Task<string> PutAsync(string url, object data, string contentType = "application/json")
        {
            try
            {
                string json = JsonConvert.SerializeObject(data);
                var content = new StringContent(json, Encoding.UTF8, contentType);
                HttpResponseMessage response = await _httpClient.PutAsync(API_URL + url, content);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsStringAsync();
            }
            catch (HttpRequestException ex)
            {
                throw new Exception($"PUT请求失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 发送DELETE请求
        /// </summary>
        /// <param name="url">请求地址</param>
        /// <returns>是否成功</returns>
        public static async Task<bool> DeleteAsync(string url)
        {
            try
            {
                HttpResponseMessage response = await _httpClient.DeleteAsync(API_URL + url);
                return response.IsSuccessStatusCode;
            }
            catch (HttpRequestException ex)
            {
                throw new Exception($"DELETE请求失败: {ex.Message}");
            }
        }
    }
}
