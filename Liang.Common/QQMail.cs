using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Liang.Common
{

    public class QQMail
    {
        public static QQMail Instance = new Lazy<QQMail>(() => new QQMail()).Value;

        public string ToEmail = "";
        //3902051285@qq.com
        // 定义发件人和收件人的邮箱地址
        public string fromEmail = "1669948604@qq.com";  // 替换为你的QQ邮箱

        public string fromEmailKey = "nyaqahgjoyhydbjb";  // 替换为你的QQ邮箱

        
        public void SendMail(string toEmail, MailMessage Message)
        {
            if (string.IsNullOrWhiteSpace(toEmail))
                return;

            //实例化一个发送邮件类。
            MailMessage mailMessage = new MailMessage();
            //发件人邮箱地址，方法重载不同，可以根据需求自行选择。
            mailMessage.From = new MailAddress(fromEmail);
            //收件人邮箱地址。
            mailMessage.To.Add(new MailAddress(toEmail));
            //抄送人邮箱地址。
            //message.CC.Add(sender);
            //邮件标题。
            mailMessage.Subject = Message.Subject;
            //邮件内容。
            mailMessage.Body = Message.Body;
            //是否支持内容为HTML。
            //mailMessage.IsBodyHtml = true;
            //实例化一个SmtpClient类。
            SmtpClient client = new SmtpClient();
            client.Port = 587;
            //在这里使用的是qq邮箱，所以是smtp.qq.com，如果你使用的是126邮箱，那么就是smtp.126.com。
            //client.Host = "smtp.163.com";
            client.Host = "smtp.qq.com";
            //使用安全加密连接（是否启用SSL）
            client.EnableSsl = true;
            //设置超时时间
            //client.Timeout = 10000;
            //不和请求一块发送。
            client.UseDefaultCredentials = false;
            //验证发件人身份(发件人的邮箱，邮箱里的生成授权码);
            client.Credentials = new NetworkCredential(fromEmail, fromEmailKey);//szcodirtgvjgbfii
                                                                                      //网易邮箱客户端授权码DJURBEKTXEWXQATX
                                                                                      //client.Credentials = new NetworkCredential("liulijun3236@163.com", "ZAJDNCKWHUBHQIMY");
            try
            {
                //发送
                client.Send(mailMessage);
                //发送成功
            }
            catch (Exception)//发送异常
            {
                //发送失败
                //System.IO.File.WriteAllText(@"C:\test.txt", e.ToString(), Encoding.UTF8);
            }
        }

   
        public void SendMail(string toEmail, MailMessage message, List<MatAttachment> attachments = null)
        {
            if (string.IsNullOrEmpty(toEmail) || message == null) return;

            using (MailMessage mailMessage = new MailMessage())
            {
                mailMessage.From = new MailAddress(fromEmail);
                mailMessage.To.Add(new MailAddress(toEmail));
                mailMessage.Subject = message.Subject;
                mailMessage.Body = message.Body;
                mailMessage.IsBodyHtml = message.IsBodyHtml;

                // 添加附件
                if (attachments != null)
                {
                    foreach (var attachment in attachments)
                    {
                        if (IsValidOpenCvSharpMat(attachment.Mat))
                        {
                            var mailAttachment = CreateAttachmentWithQuality(attachment);
                            if (mailAttachment != null)
                            {
                                mailMessage.Attachments.Add(mailAttachment);
                            }
                        }
                    }
                }

                using (SmtpClient client = new SmtpClient())
                {
                    ConfigureSmtpClient(client);

                    try
                    {
                        client.Send(mailMessage);
                    }
                    catch (Exception ex)
                    {
                        // 异常处理
                    }
                }
            }
        }

        private Attachment CreateAttachmentWithQuality(MatAttachment matAttachment)
        {
            try
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    // 设置压缩参数
                    var parameters = new List<int>
                    {
                        (int)OpenCvSharp.ImwriteFlags.JpegQuality,
                        Math.Clamp(matAttachment.Quality, 0, 100)
                    };

                    // 保存到内存流
                    byte[] imageData = matAttachment.Mat.ImEncode($".{matAttachment.Format}", parameters.ToArray());
                    ms.Write(imageData, 0, imageData.Length);
                    ms.Position = 0;

                    return new Attachment(ms,
                        string.IsNullOrEmpty(matAttachment.FileName)
                            ? $"image_{DateTime.Now:yyyyMMddHHmmss}.{matAttachment.Format}"
                            : matAttachment.FileName,
                        GetMediaType(matAttachment.Format));
                }
            }
            catch
            {
                return null;
            }
        }

        private bool IsValidOpenCvSharpMat(OpenCvSharp.Mat mat)
        {
            return mat != null && !mat.IsDisposed && !mat.Empty() && mat.Width > 0 && mat.Height > 0;
        }

        // 获取媒体类型
        private string GetMediaType(string format)
        {
            format = format.ToLower();

            if (format == "jpg" || format == "jpeg")
            {
                return MediaTypeNames.Image.Jpeg;
            }
            else if (format == "png")
            {
                return "image/png";
            }
            else if (format == "bmp")
            {
                return "image/bmp";
            }
            else if (format == "gif")
            {
                return "image/gif";
            }
            else
            {
                return MediaTypeNames.Image.Jpeg;
            }
        }

        // SMTP客户端配置
        private void ConfigureSmtpClient(SmtpClient client)
        {
            client.Port = 587;
            client.Host = "smtp.qq.com";
            client.EnableSsl = true;
            client.UseDefaultCredentials = false;
            client.Credentials = new NetworkCredential(fromEmail, fromEmailKey);
        }
    }

    public class MatAttachment
    {
        public OpenCvSharp.Mat Mat { get; set; }
        public string FileName { get; set; }
        public string Format { get; set; } = "jpg";
        public int Quality { get; set; } = 95; // 0-100
    }

}
