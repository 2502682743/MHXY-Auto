using Liang.Help.Min;

namespace Liang.Advertising
{
    public class SystemIdentifierAPI
    {
        // 密钥和初始化向量（可以根据需要更改）
        private static readonly string EncryptionKey = "0123456789abcdef"; // 16 字节（128 位）密钥
        private static readonly string Iv = "abcdef9876543210"; // 16 字节初始化向量

        /// <summary>
        /// 生成加密后的指纹并返回
        /// </summary>
        /// <param name="additionalNumber"></param>
        /// <returns></returns>
        public static string GetEncryptedSystemFingerprint(string additionalNumber)
        {
            // 使用 AES 加密
            string encryptedFingerprint = EncryptionHelper.Encrypt(additionalNumber, EncryptionKey, Iv);

            return encryptedFingerprint;
        }

        /// <summary>
        /// 解密并获取附加的数字
        /// </summary>
        /// <param name="encryptedFingerprint"></param>
        /// <returns></returns>
        public static string GetDecryptedNumber(string encryptedFingerprint)
        {
            // 解密
            string decrypted = EncryptionHelper.Decrypt(encryptedFingerprint, EncryptionKey, Iv);

            // 获取数字部分（假设数字是加在最后的）
            return decrypted;
        }
    }
}
