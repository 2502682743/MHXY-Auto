using Liang.ConfigIni;
using Liang.Model;
using Liang.Model.AiAgent;
using Liang.NotificationLib;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Newtonsoft.Json.Linq;
using System;
using System.Threading.Tasks;
using System.Web;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace Liang.MHSY
{
    /// <summary>
    /// AiAgentWindow.xaml 的交互逻辑
    /// </summary>
    public partial class AiAgentWindow : Window
    {

        private IAiAgentService _aiAgentService;

        private bool _webViewInitialized = false;
        public bool _isProcessing = false;
        private System.Threading.CancellationTokenSource _cancellationTokenSource;
        private bool _navigationCompletedHandlerAdded = false;
        private bool _firstLoadCompleted = false;  // 首次全量加载是否完成

        public AiAgentWindow()
        {
            this._aiAgentService = ((App)System.Windows.Application.Current).ServiceProvider
        .GetRequiredService<IAiAgentService>();

            InitializeComponent();

            // 检查 DeepSeekBaseUrl 是否为空，禁用发送按钮
            CheckDeepSeekBaseUrl();

            // 异步初始化WebView2
            _ = InitializeWebViewAsync();
            // 重定向控制台输出到聊天窗口
            Console.SetOut(new ConsoleWriter(message =>
            {
                Dispatcher.Invoke(() => AddMessage("系统", message, Brushes.Gray));
            }));
        }

        private void CheckDeepSeekBaseUrl()
        {
            if (string.IsNullOrWhiteSpace(Liang.Model.APPData.Instance.DeepSeekBaseUrl))
            {
                SendButton.IsEnabled = false;
                AddMessage("系统", "DeepSeekBaseUrl 为空，发送功能已禁用", Brushes.Red);
            }
            else
            {
                SendButton.IsEnabled = true;
            }
        }

        private async Task InitializeWebViewAsync()
        {
            if (ChatWebView != null)
            {
                try
                {
                    await ChatWebView.EnsureCoreWebView2Async();
                    _webViewInitialized = true;

                    // 绑定导航完成事件（用于滚动）
                    if (!_navigationCompletedHandlerAdded)
                    {
                        _navigationCompletedHandlerAdded = true;
                    }

                    // 先初始化AI Agent（会添加系统消息到列表）
                    InitializeAiAgent();

                    // 再加载全部历史消息（此时列表已包含系统消息）
                    LoadFullChatHistory();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error initializing WebView2: {ex.Message}");
                }
            }
        }
        private void InitializeAiAgent()
        {
            try
            {
                _aiAgentService = new AiAgentService();
                _aiAgentService.Initialize(true);
                AddMessage("系统", "AI Agent 初始化成功！", Brushes.Green);
            }
            catch (Exception ex)
            {
                AddMessage("系统", $"AI Agent 初始化失败：{ex.Message}", Brushes.Red);
            }
        }

        private async void SendButton_Click(object sender, RoutedEventArgs e)
        {
            SendButtonMessage();
        }

        public async void SendButtonMessage()
        {
            if (_isProcessing)
            {
                // 取消AI处理
                _cancellationTokenSource?.Cancel();
                AddMessage("系统", "正在取消AI对话...", Brushes.Orange);
            }
            else
            {
                await SendMessage();
            }
        }

        public void AddMessage(string content)
        {
            InputTextBox.Text = content;
        }

        private async void InputTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            // 普通Enter键发送消息，Shift+Enter换行
            if (e.Key == Key.Enter)
            {
                if (Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift))
                {
                    // Shift+Enter 插入换行符
                    e.Handled = true;
                    int caretIndex = InputTextBox.CaretIndex;
                    InputTextBox.Text = InputTextBox.Text.Insert(caretIndex, Environment.NewLine);
                    InputTextBox.CaretIndex = caretIndex + Environment.NewLine.Length;
                }
                else if (!_isProcessing)
                {
                    // 普通Enter键发送消息
                    e.Handled = true;
                    await SendMessage();
                }
            }
        }

        private async Task SendMessage()
        {
            string message = InputTextBox.Text.Trim();
            if (string.IsNullOrEmpty(message) || _isProcessing)
                return;

            // 添加用户消息
            AddMessage("我", message, Brushes.Blue);
            InputTextBox.Clear();

            // 开始处理，禁用发送按钮并更改为暂停
            _isProcessing = true;
            SendButton.Content = "暂停";
            SendButton.IsEnabled = true;

            try
            {
                // 创建取消令牌
                _cancellationTokenSource = new System.Threading.CancellationTokenSource();

                // 调用AI Agent服务
                string response = await _aiAgentService.ChatAsync(message, _cancellationTokenSource.Token);
                // 添加AI回复
                AddMessage("AI", response, Brushes.Green);
            }
            catch (System.OperationCanceledException)
            {
                AddMessage("系统", "AI对话已被取消", Brushes.Orange);
            }
            catch (Exception ex)
            {
                AddMessage("系统", $"发送消息失败：{ex.Message}", Brushes.Red);
            }
            finally
            {
                // 处理完成，恢复发送按钮
                _isProcessing = false;
                SendButton.Content = "发送";
                _cancellationTokenSource?.Dispose();
                _cancellationTokenSource = null;
            }
        }

        private System.Collections.Generic.List<(string sender, string content, Brush color)> _messages = new System.Collections.Generic.List<(string sender, string content, Brush color)>();

        public void AddMessage(string sender, string content, Brush color)
        {
            // 添加消息到列表
            _messages.Add((sender, content, color));

            //// 限制消息数量为1000条
            //if (_messages.Count > 1000)
            //{
            //    _messages.RemoveAt(0);
            //    // 由于移除了最早消息，重新加载全部内容以保证 DOM 同步
            //    if (_webViewInitialized && _firstLoadCompleted)
            //    {
            //        Dispatcher.Invoke(() => LoadFullChatHistory());
            //    }
            //    return;
            //}

            // 更新 WebView 内容
            if (_webViewInitialized && _firstLoadCompleted)
            {
                // 增量追加
                Dispatcher.Invoke(async () => await AppendMessageAsync(sender, content));
            }
            // 如果首次加载还未完成，那么全量加载时会包含所有消息，无需额外操作
        }

        private async void LoadFullChatHistory()
        {
            if (ChatWebView == null || !_webViewInitialized)
                return;

            string messagesHtml = BuildMessagesHtml();
            string fullHtml = GetFullHtmlWithMessages(messagesHtml);

            try
            {
                ChatWebView.NavigateToString(fullHtml);
                // 等待页面渲染完成
                await Task.Delay(200);

                // 滚动到底部
                string scrollScript = @"
            var bottomMarker = document.getElementById('bottomMarker');
            if (bottomMarker) {
                bottomMarker.scrollIntoView({ behavior: 'smooth', block: 'end' });
            } else {
                window.scrollTo(0, document.body.scrollHeight);
            }
        ";
                await ChatWebView.CoreWebView2.ExecuteScriptAsync(scrollScript);

                _firstLoadCompleted = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error loading full chat history: {ex.Message}");
            }
        }

        // 构建所有消息的HTML片段
        private string BuildMessagesHtml()
        {
            string messagesHtml = "";
            foreach (var message in _messages)
            {
                messagesHtml += BuildSingleMessageHtml(message.sender, message.content);
            }
            return messagesHtml;
        }

        // 构建单条消息的HTML
        private string BuildSingleMessageHtml(string sender, string content)
        {
            string cssClass = "system";
            if (sender == "我")
                cssClass = "user";
            else if (sender == "AI")
                cssClass = "ai";

            string escapedContent = HttpUtility.HtmlEncode(content);
            string escapedSender = HttpUtility.HtmlEncode(sender);

            return $@"
            <div class='message {cssClass}'>
                <span class='sender'>{escapedSender}:</span>
                <span class='content'>{escapedContent}</span>
            </div>
            ";
        }

        private string GetFullHtmlWithMessages(string messagesHtml)
        {
            return "<html>" +
                "<head>" +
                "<meta charset='utf-8' />" +
                "<style>" +
                "html, body {" +
                "    margin: 0; padding: 0; height: 100%; overflow-y: auto;" +
                "}" +
                "body {" +
                "    font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif;" +
                "    background-color: #ffffff;" +
                "    color: #333333;" +
                "    line-height: 1.6;" +
                "    min-height: 100%;" +
                "}" +
                "#messages {" +
                "    padding: 10px;" +
                "    display: flex;" +
                "    flex-direction: column;" +
                "}" +
                ".message {" +
                "    margin-bottom: 16px;" +
                "    padding: 12px 16px;" +
                "    border-radius: 8px;" +
                "    background-color: #f8f9fa;" +
                "    max-width: 90%;" +
                "}" +
                ".message.user {" +
                "    background-color: #e3f2fd;" +
                "    align-self: flex-end;" +
                "    border-bottom-right-radius: 2px;" +
                "}" +
                ".message.ai {" +
                "    background-color: #f1f8e9;" +
                "    align-self: flex-start;" +
                "    border-bottom-left-radius: 2px;" +
                "}" +
                ".message.system {" +
                "    background-color: transparent;" +
                "    align-self: center;" +
                "    max-width: 80%;" +
                "    text-align: center;" +
                "    font-size: 12px;" +
                "}" +
                ".sender {" +
                "    font-weight: 600;" +
                "    margin-right: 8px;" +
                "    font-size: 14px;" +
                "}" +
                ".content {" +
                "    word-wrap: break-word;" +
                "    font-size: 14px;" +
                "}" +
                ".user .sender {" +
                "    color: #1976d2;" +
                "}" +
                ".ai .sender {" +
                "    color: #388e3c;" +
                "}" +
                ".system .sender {" +
                "    color: #757575;" +
                "}" +
                "</style>" +
                "</head>" +
                "<body>" +
                "<div id='messages'>" + messagesHtml + "<div id='bottomMarker'></div></div>" +
                "<script>" +
                "function forceScrollToBottom() {" +
                "    window.scrollTo(0, document.body.scrollHeight);" +
                "}" +
                "function ensureScrollToBottom(retryCount) {" +
                "    if (retryCount === undefined) retryCount = 0;" +
                "    var maxRetries = 10;" +
                "    forceScrollToBottom();" +
                "    var isAtBottom = (window.innerHeight + window.pageYOffset) >= document.body.scrollHeight - 5;" +
                "    if (!isAtBottom && retryCount < maxRetries) {" +
                "        setTimeout(function() { ensureScrollToBottom(retryCount + 1); }, 50);" +
                "    }" +
                "}" +
                "window.addEventListener('load', function() { ensureScrollToBottom(); });" +
                "window.addEventListener('resize', function() { ensureScrollToBottom(); });" +
                "</script>" +
                "</body>" +
                "</html>";
        }


        private async Task AppendMessageAsync(string sender, string content)
        {
            if (!_webViewInitialized || !_firstLoadCompleted || ChatWebView?.CoreWebView2 == null)
                return;

            string messageHtml = BuildSingleMessageHtml(sender, content);
            string escapedHtml = HttpUtility.JavaScriptStringEncode(messageHtml);

            // 使用 scrollIntoView 滚动到最新消息
            string script = $@"
        var messagesDiv = document.getElementById('messages');
        if (messagesDiv) {{
            messagesDiv.insertAdjacentHTML('beforeend', '{escapedHtml}');
            var lastMessage = messagesDiv.lastElementChild;
            if (lastMessage) {{
                lastMessage.scrollIntoView({{ behavior: 'smooth', block: 'end' }});
            }}
        }}
    ";

            try
            {
                await ChatWebView.CoreWebView2.ExecuteScriptAsync(script);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error appending message: {ex.Message}");
                // 失败则回退到全量加载
                Dispatcher.Invoke(() => LoadFullChatHistory());
            }
        }

        // 控制台输出重定向类
        private class ConsoleWriter : System.IO.TextWriter
        {
            private Action<string> _writeAction;

            public ConsoleWriter(Action<string> writeAction)
            {
                _writeAction = writeAction;
            }

            public override void Write(string value)
            {
                _writeAction(value);
            }

            public override void WriteLine(string value)
            {
                _writeAction(value + Environment.NewLine);
            }

            public override System.Text.Encoding Encoding
            {
                get { return System.Text.Encoding.UTF8; }
            }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            this.Left = 0; this.Top = 322;
            // 确保 WebView2 有尺寸
            if (ChatWebView != null && ChatWebView.Width == 0)
            {
                ChatWebView.Width = this.Width;
                ChatWebView.Height = this.Height - 100; // 根据实际布局调整
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // 阻止窗口关闭
            e.Cancel = true;
        }

    }
}