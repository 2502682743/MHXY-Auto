using Liang.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Liang.Common
{
    public class FileDownloader
    {
        public static FileDownloader Instance = new Lazy<FileDownloader>(() => new FileDownloader()).Value;

        /// <summary>
        /// 下载进度（0.0 到 1.0）
        /// </summary>
        public double Progress { get; private set; }

        /// <summary>
        /// 下载文件并追踪进度
        /// </summary>
        public async Task DownloadFileAsync(string url, string destinationPath)
        {
            using (HttpClient client = new HttpClient())
            {
                try
                {
                    using (HttpResponseMessage response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
                    {
                        response.EnsureSuccessStatusCode();

                        var totalBytes = response.Content.Headers.ContentLength ?? -1L;
                        var canReportProgress = totalBytes != -1;

                        using (Stream contentStream = await response.Content.ReadAsStreamAsync(),
                                      fileStream = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            var buffer = new byte[8192];
                            long totalRead = 0;
                            int bytesRead;

                            while ((bytesRead = await contentStream.ReadAsync(buffer, 0, buffer.Length)) > 0)
                            {
                                await fileStream.WriteAsync(buffer, 0, bytesRead);
                                totalRead += bytesRead;

                                if (canReportProgress)
                                {
                                    Progress = (double)totalRead / totalBytes;
                                    Console.WriteLine($"下载进度: {Progress:P1}");
                                }
                            }

                            Progress = 1.0; // 下载完成
                        }
                    }

                    Console.WriteLine("下载完成！");
                }
                catch (Exception ex)
                {
                    Console.WriteLine("下载失败: " + ex.Message);
                    throw;
                }
            }
        }
    }
}
