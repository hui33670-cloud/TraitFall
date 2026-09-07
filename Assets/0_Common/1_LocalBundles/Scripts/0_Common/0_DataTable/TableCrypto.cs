using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// TableData bin 파일 암호화/복호화. 키는 원본 파일명("{fileName}.json")에서 SHA256으로 파생한다.
/// 리버스 엔지니어링 방지 목적이 아니라, bin 파일을 텍스트로 열어 값을 바로 읽지 못하게 하는 용도.
/// Editor의 TableBinGenerator(암호화)와 런타임 TableLoader(복호화)가 같이 사용한다.
/// </summary>
public static class TableCrypto
{
    public static byte[] Encrypt(string plainText, string keySource)
    {
        var plainBytes = Encoding.UTF8.GetBytes(plainText);

        using (var aes = Aes.Create())
        {
            aes.Key = DeriveKey(keySource);
            aes.GenerateIV();

            using (var encryptor = aes.CreateEncryptor())
            using (var stream = new MemoryStream())
            {
                //!< 복호화 때 필요하므로 IV를 암호문 앞에 그대로 붙여둔다.
                stream.Write(aes.IV, 0, aes.IV.Length);
                using (var cryptoStream = new CryptoStream(stream, encryptor, CryptoStreamMode.Write))
                {
                    cryptoStream.Write(plainBytes, 0, plainBytes.Length);
                }
                return stream.ToArray();
            }
        }
    }

    public static string Decrypt(byte[] cipherBytes, string keySource)
    {
        using (var aes = Aes.Create())
        {
            aes.Key = DeriveKey(keySource);

            var iv = new byte[16];
            Array.Copy(cipherBytes, 0, iv, 0, iv.Length);
            aes.IV = iv;

            using (var decryptor = aes.CreateDecryptor())
            using (var stream = new MemoryStream(cipherBytes, iv.Length, cipherBytes.Length - iv.Length))
            using (var cryptoStream = new CryptoStream(stream, decryptor, CryptoStreamMode.Read))
            using (var reader = new StreamReader(cryptoStream, Encoding.UTF8))
            {
                return reader.ReadToEnd();
            }
        }
    }

    static byte[] DeriveKey(string keySource)
    {
        using (var sha256 = SHA256.Create())
            return sha256.ComputeHash(Encoding.UTF8.GetBytes(keySource));
    }
}
