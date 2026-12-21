using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using IranDesk.Core.Exceptions;
using Microsoft.Extensions.Logging;

namespace IranDesk.Adapters.Soroush.Protocol;

/// <summary>سازندهٔ درخواست‌های TL مرحلهٔ دست‌دادن (شناسه‌های راستی‌آزمایی‌شده).</summary>
public static class HandshakeTl
{
    public const uint ReqPqMulti = 0xBE7E8EF1;
    public const uint ResPq = 0x05162463;
    public const uint PQInnerData = 0x83C95AEC;
    public const uint ReqDhParams = 0xD712E4BE;
    public const uint ServerDhParamsOk = 0xD0E8075C;
    public const uint ServerDhParamsFail = 0x79CC0BE7;
    public const uint ServerDhInnerData = 0xB5890DBA;
    public const uint ClientDhInnerData = 0x6643B654;
    public const uint SetClientDhParams = 0xF5045F1F;
    public const uint DhGenOk = 0x3BCBF734;
    public const uint DhGenRetry = 0x46DC1FB9;
    public const uint DhGenFail = 0xA69BCC6A;
    public const uint RpcError = 0x2144CA19;
    public const uint VectorCtor = 0x1CB5C415;
    public const uint MessageContainer = 0x73F1F8DC;
    public const uint BadServerSalt = 0xEDAB447B;
    public const uint GzipPacked = 0x3072CFA1;
    public const uint RpcResult = 0xF35C6D01;
    public const uint NewSessionCreated = 0x9EC20908;
    public const uint MsgsAck = 0x62D6B459;
    public const uint Pong = 0x347773C5;
    public const uint MsgDetailedInfo = 0x276D3EC6;

    public static byte[] BuildReqPqMulti(BigInteger nonce)
    {
        var w = new TlWriter();
        w.WriteUInt(ReqPqMulti);
        // int128: 16 بایت خام (LE نمایش BigInteger — الگوی مرجع raw bytes)
        w.WriteRawBytes(ToRaw16(nonce));
        return w.ToArray();
    }

    public static byte[] BuildPqInnerData(BigInteger pq, byte[] p, byte[] q, BigInteger nonce, byte[] serverNonce16, byte[] newNonce32)
    {
        var w = new TlWriter();
        w.WriteUInt(PQInnerData);
        w.WriteBigIntBytes(pq);
        w.WriteBytes(p);
        w.WriteBytes(q);
        w.WriteRawBytes(ToRaw16(nonce));
        w.WriteRawBytes(serverNonce16);
        w.WriteRawBytes(newNonce32);
        return w.ToArray();
    }

    public static byte[] BuildReqDhParams(BigInteger nonce, byte[] serverNonce16, byte[] p, byte[] q, long fingerprint, byte[] encryptedData)
    {
        var w = new TlWriter();
        w.WriteUInt(ReqDhParams);
        w.WriteRawBytes(ToRaw16(nonce));
        w.WriteRawBytes(serverNonce16);
        w.WriteBytes(p);
        w.WriteBytes(q);
        w.WriteLong(fingerprint);
        w.WriteBytes(encryptedData);
        return w.ToArray();
    }

    public static byte[] BuildClientDhInnerData(BigInteger nonce, byte[] serverNonce16, long retryId, byte[] gB)
    {
        var w = new TlWriter();
        w.WriteUInt(ClientDhInnerData);
        w.WriteRawBytes(ToRaw16(nonce));
        w.WriteRawBytes(serverNonce16);
        w.WriteLong(retryId);
        w.WriteBytes(gB);
        return w.ToArray();
    }

    /// <summary>نمایش خام ۱۶ بایتی nonce (LE مطابق الگوی مرجع int128).</summary>
    public static byte[] ToRaw16(BigInteger value)
    {
        var le = value.ToByteArray();
        var result = new byte[16];
        var count = Math.Min(le.Length, 16);
        Array.Copy(le, result, count);
        // اگر منفی/طول کم: قرارداد مرجع raw bytes LE با بایت علامت؛ برای nonce تصادفی کافی است
        return result;
    }
}

/// <summary>
/// دست‌دادن کامل کلید احراز هویت MTProto (الگوریتم استاندارد ۴ مرحله‌ای، مطابق مرجع راستی‌آزمایی‌شده).
/// خروجی: کلید ۲۵۶ بایتی + server_salt جدید + اختلاف زمانی با سرور.
/// </summary>
public sealed class MtprotoAuthKeyHandshake(ObfuscatedConnection connection, ILogger? logger = null)
{
    /// <summary>سازندهٔ server_DH_params_fail مخصوص سروش پلاس.</summary>
    private const uint ServerDhParamsFailSoroush = 0x79CB045D;

    private enum RsaScheme
    {
        HybridAes,
        Classic
    }

    /// <summary>خطای داخلی: سرور DH fail داد — نیاز به اتصال تازه و طرح متناوب.</summary>
    private sealed class ServerDhFailedException : Exception { }

    /// <summary>
    /// دست‌دادن کامل کلید احراز هویت MTProto.
    /// سرورهای سروش پلاس پشت توزیع‌کننده دو رفتار دارند (بعضی اتصال‌ها طرح hybrid و
    /// برخی طرح کلاسیک را می‌پذیرند)؛ بنابراین روی fail، اتصال تازه می‌سازیم و با
    /// طرح متناوب دوباره تلاش می‌کنیم (تا ۶ دور).
    /// </summary>
    public async Task<(MtprotoAuthKey Key, long ServerSalt, int TimeOffset)> ExecuteAsync(CancellationToken ct = default)
    {
        Exception? lastError = null;
        for (var round = 0; round < 6; round++)
        {
            // تناوب طرح‌ها: دورهای زوج hybrid، دورهای فرد classic
            var scheme = round % 2 == 0 ? RsaScheme.HybridAes : RsaScheme.Classic;
            try
            {
                return await ExecuteOnceAsync(scheme, ct);
            }
            catch (ServerDhFailedException ex)
            {
                lastError = ex;
                logger?.LogWarning("دست‌دادن با طرح {Scheme} روی این اتصال رد شد؛ اتصال تازه و طرح متناوب…", scheme);
                await connection.ReconnectAsync(ct);
            }
        }
        throw new AdapterNetworkException("همهٔ تلاش‌های دست‌دادن کلید با پاسخ fail سرور مواجه شد.", lastError);
    }

    private async Task<(MtprotoAuthKey Key, long ServerSalt, int TimeOffset)> ExecuteOnceAsync(RsaScheme scheme, CancellationToken ct)
    {
        var plain = new MtprotoPlainSender(connection);

        // مرحله ۱: req_pq_multi
        var nonce = MtprotoPrimitives.RandomNonce16();
        var resPq = await plain.SendAsync(HandshakeTl.BuildReqPqMulti(nonce), ct);
        var reader = new TlReader(resPq);
        var ctor = reader.ReadUInt();
        if (ctor != HandshakeTl.ResPq)
            throw new AdapterNetworkException($"پاسخ مرحلهٔ ۱ دست‌دادن، resPQ نبود (خوانده‌شده: 0x{ctor:X8}).");
        var rawNonce = reader.ReadRawBytes(16);
        if (!rawNonce.SequenceEqual(HandshakeTl.ToRaw16(nonce)))
            throw new AdapterNetworkException("nonce مرحلهٔ ۱ از سرور نامعتبر بود.");
        var rawServerNonce = reader.ReadRawBytes(16);
        var pqBytes = reader.ReadBytes();
        var pq = MtprotoPrimitives.FromBigEndianUnsigned(pqBytes);
        // fingerprints به‌صورت Vector<long> است: سازندهٔ وکتور + تعداد + آیتم‌ها
        var vectorCtor = reader.ReadUInt();
        if (vectorCtor != HandshakeTl.VectorCtor)
            throw new AdapterNetworkException($"ساختار وکتور اثرانگشت‌ها نامعتبر بود (وکتور: 0x{vectorCtor:X8}).");
        var fingerprintCount = reader.ReadInt();
        var fingerprints = new long[fingerprintCount];
        for (var i = 0; i < fingerprintCount; i++) fingerprints[i] = reader.ReadLong();
        logger?.LogDebug("resPQ دریافت شد: {Count} اثرانگشت.", fingerprintCount);

        // اولین اثرانگشتی که کلید آن را داریم
        var fingerprint = fingerprints.FirstOrDefault(fp => SoroushServerKeys.KeysByFingerprint.ContainsKey(fp));
        if (fingerprint == 0 && !fingerprints.Contains(0))
            throw new AdapterNetworkException("هیچ کلید RSA سرور با اثرانگشت‌های اعلامی سازگار نبود؛ کلیدهای سرور باید به‌روزرسانی شوند.");

        // مرحله ۲: تجزیهٔ pq و رمزنگاری با طرح انتخابی
        var (pBig, qBig) = PqSolver.Factorize(pq);
        var p = MtprotoPrimitives.GetByteArray(pBig);
        var q = MtprotoPrimitives.GetByteArray(qBig);
        var newNonce = MtprotoPrimitives.RandomBytes(32);

        var pqInner = HandshakeTl.BuildPqInnerData(pq, p, q, nonce, rawServerNonce, newNonce);
        var key = FindKeyByLongFingerprint(fingerprint)
            ?? throw new AdapterNetworkException("کلید RSA برای اثرانگشت انتخابی یافت نشد.");
        var encrypted = scheme switch
        {
            RsaScheme.HybridAes => HybridRsaAesEncrypt(pqInner, key),
            _ => ClassicRsaEncrypt(pqInner, key),
        };

        var serverDhParams = await plain.SendAsync(
            HandshakeTl.BuildReqDhParams(nonce, rawServerNonce, p, q, fingerprint, encrypted), ct);

        var dhReader = new TlReader(serverDhParams);
        var dhCtor = dhReader.ReadUInt();
        if (dhCtor is ServerDhParamsFailSoroush or HandshakeTl.ServerDhParamsFail)
            throw new ServerDhFailedException();
        if (dhCtor != HandshakeTl.ServerDhParamsOk)
            throw new AdapterNetworkException($"پاسخ مرحلهٔ ۲ دست‌دادن نامعتبر بود (خوانده‌شده: 0x{dhCtor:X8}).");
        logger?.LogInformation("DIAG2 serverDhParams len={Len} hex={Hex}", serverDhParams.Length, Convert.ToHexString(serverDhParams));
        dhReader.Skip(16); // nonce
        dhReader.Skip(16); // server_nonce
        var encryptedAnswer = dhReader.ReadBytes();
        logger?.LogInformation("DIAG2 encAnswer len={Len}", encryptedAnswer.Length);

        // مرحله ۳: رمزگشایی server_DH_inner_data با کلید موقت
        var (tmpKey, tmpIv) = MtprotoKeys.GenerateKeyDataFromNonce(rawServerNonce, newNonce);
        if (encryptedAnswer.Length % 16 != 0)
            throw new AdapterNetworkException("اندازهٔ پاسخ رمز شده DH نامعتبر بود.");
        var plainAnswer = AesIgeCipher.Decrypt(encryptedAnswer, tmpKey, tmpIv);
        // ۲۰ بایت اول SHA1(inner) است
        var innerReader = new TlReader(plainAnswer[20..]);
        if (innerReader.ReadUInt() != HandshakeTl.ServerDhInnerData)
            throw new AdapterNetworkException("server_DH_inner_data نامعتبر بود.");
        innerReader.Skip(16); // nonce
        innerReader.Skip(16); // server_nonce
        var g = innerReader.ReadInt();
        var dhPrimeBytes = innerReader.ReadBytes();
        var gABytes = innerReader.ReadBytes();
        var serverTime = innerReader.ReadInt();
        var timeOffset = serverTime - (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        var dhPrime = MtprotoPrimitives.FromBigEndianUnsigned(dhPrimeBytes);
        var gA = MtprotoPrimitives.FromBigEndianUnsigned(gABytes);

        // بررسی محدودهٔ امن طبق توصیهٔ پروتکل
        ValidateDh(g, gA, dhPrime);

        var b = MtprotoPrimitives.RandomUnsigned(256);
        var gB = BigInteger.ModPow(g, b, dhPrime);
        var gab = BigInteger.ModPow(gA, b, dhPrime);
        ValidateModExp(gB, dhPrime);

        var clientDhInner = HandshakeTl.BuildClientDhInnerData(nonce, rawServerNonce, 0, MtprotoPrimitives.GetByteArray(gB));
        var clientDhHashed = SHA1.HashData(clientDhInner).Concat(clientDhInner).ToArray();
        // padding تا مضرب ۱۶ با بایت‌های تصادفی (الگوی مرجع encryptIge)
        var rem = clientDhHashed.Length % 16;
        if (rem != 0)
            clientDhHashed = clientDhHashed.Concat(MtprotoPrimitives.RandomBytes(16 - rem)).ToArray();
        var clientDhEncrypted = AesIgeCipher.Encrypt(clientDhHashed, tmpKey, tmpIv);

        var dhGen = await plain.SendAsync(
            new TlWriter().WriteUInt(HandshakeTl.SetClientDhParams)
                .WriteRawBytes(HandshakeTl.ToRaw16(nonce))
                .WriteRawBytes(rawServerNonce)
                .WriteBytes(clientDhEncrypted).ToArray(), ct);

        var genReader = new TlReader(dhGen);
        var genCtor = genReader.ReadUInt();
        var nonceNumber = genCtor switch
        {
            HandshakeTl.DhGenOk => 1,
            HandshakeTl.DhGenRetry => 2,
            HandshakeTl.DhGenFail => 3,
            _ => throw new AdapterNetworkException($"پاسخ مرحلهٔ ۳ دست‌دادن نامعتبر بود (0x{genCtor:X8}).")
        };
        genReader.Skip(16 + 16); // nonce + server_nonce
        var serverHash = genReader.ReadLong();

        var authKey = new MtprotoAuthKey(MtprotoPrimitives.GetByteArray(gab));
        var expectedHash = authKey.CalcNewNonceHash(newNonce, nonceNumber);
        if (serverHash != expectedHash)
            throw new AdapterNetworkException("new_nonce_hash سرور با محاسبهٔ کلاینت مطابقت نداشت.");
        if (genCtor != HandshakeTl.DhGenOk)
            throw new AdapterNetworkException("سرور DH را تأیید نکرد؛ تلاش مجدد لازم است.");

        // در MTProto 2.0 مقدار اولیهٔ salt صفر است و سرور با new_session_created مقدار واقعی را می‌دهد
        var serverSalt = 0L;
        logger?.LogInformation("دست‌دادن کلید MTProto با موفقیت انجام شد (time offset: {Offset} ثانیه).", timeOffset);
        return (authKey, serverSalt, timeOffset);
    }

    /// <summary>
    /// طرح رمز مرحلهٔ ۲ سروش پلاس: RSA-AES هیبریدی (راستی‌آزمایی‌شده با کلاینت وب رسمی):
    /// S = TL(pq_inner) + padding تصادفی تا ۱۹۲ بایت
    /// A = reverse(S)؛ aesKey تصادفی ۳۲ بایتی؛ h = SHA256(aesKey ‖ S)
    /// o = AES_IGE(key=aesKey، iv=صفر).encrypt(A ‖ h)
    /// a = aesKey XOR SHA256(o)
    /// ورودی RSA = a ‖ o   (۲۵۶ بایت big-endian) → modPow(e=65537، n)
    /// </summary>
    private static byte[] HybridRsaAesEncrypt(byte[] pqInner, (BigInteger N, BigInteger E) key)
    {
        if (pqInner.Length > 144)
            throw new AdapterNetworkException("طول pq_inner_data بیش از حد مجاز است.");

        var s = new byte[192];
        pqInner.CopyTo(s, 0);
        MtprotoPrimitives.RandomBytes(192 - pqInner.Length).CopyTo(s, pqInner.Length);

        var reversed = (byte[])s.Clone();
        Array.Reverse(reversed); // A = معرف little-endian مطابق مرجع

        for (var attempt = 0; attempt < 20; attempt++)
        {
            var aesKey = MtprotoPrimitives.RandomBytes(32);
            var hash = SHA256.HashData(aesKey.Concat(s).ToArray());
            var r = reversed.Concat(hash).ToArray(); // 224 بایت
            var igeOut = AesIgeCipher.Encrypt(r, aesKey, new byte[32]);
            var aPart = Xor(aesKey, SHA256.HashData(igeOut));
            var rsaInput = aPart.Concat(igeOut).ToArray(); // 256 بایت

            var c = MtprotoPrimitives.FromBigEndianUnsigned(rsaInput);
            if (c >= key.N) continue; // مطابق مرجع: در صورت بزرگ‌تر بودن، تلاش مجدد

            var d = BigInteger.ModPow(c, key.E, key.N);
            return MtprotoPrimitives.ToPaddedBigEndian(d, 256);
        }
        throw new AdapterNetworkException("تولید بستهٔ رمز هیبریدی ناموفق بود.");
    }

    /// <summary>طرح کلاسیک MTProto: SHA1(data) + data + padding تصادفی تا ۲۵۵ بایت، سپس RSA خام.</summary>
    private static byte[] ClassicRsaEncrypt(byte[] pqInner, (BigInteger N, BigInteger E) key)
    {
        var payload = new byte[255];
        SHA1.HashData(pqInner).CopyTo(payload, 0);
        pqInner.CopyTo(payload, 20);
        MtprotoPrimitives.RandomBytes(235 - pqInner.Length).CopyTo(payload, 20 + pqInner.Length);
        return RawRsaEncrypt(payload, key);
    }

    private static byte[] Xor(byte[] a, byte[] b)
    {
        var result = new byte[Math.Min(a.Length, b.Length)];
        for (var i = 0; i < result.Length; i++)
            result[i] = (byte)(a[i] ^ b[i]);
        return result;
    }

    private static (BigInteger N, BigInteger E)? FindKeyByLongFingerprint(long fingerprint)
    {
        foreach (var (fpValue, modulus) in SoroushServerKeys.KeysByFingerprint)
        {
            var fpLong = unchecked((long)fpValue);
            if (fpLong == fingerprint)
            {
                var n = MtprotoPrimitives.FromBigEndianUnsigned(modulus);
                return (n, 65537);
            }
        }
        return null;
    }

    /// <summary>RSA خام مطابق MTProto: pow(m، e، n) خروجی ۲۵۶ بایت big-endian.</summary>
    private static byte[] RawRsaEncrypt(byte[] payload, (BigInteger N, BigInteger E) key)
    {
        var m = MtprotoPrimitives.FromBigEndianUnsigned(payload);
        var c = BigInteger.ModPow(m, key.E, key.N);
        return MtprotoPrimitives.ToPaddedBigEndian(c, 256);
    }

    private static void ValidateDh(BigInteger g, BigInteger gA, BigInteger dhPrime)
    {
        if (g <= 1 || g >= dhPrime - 1)
            throw new AdapterNetworkException("g خارج از محدودهٔ مجاز است.");
        if (gA <= 1 || gA >= dhPrime - 1)
            throw new AdapterNetworkException("g_a خارج از محدودهٔ مجاز است.");
        var safety = BigInteger.One << (2048 - 64);
        if (gA < safety || gA > dhPrime - safety)
            throw new AdapterNetworkException("g_a خارج از محدودهٔ ایمن توصیه‌شده است.");
    }

    private static void ValidateModExp(BigInteger value, BigInteger prime)
    {
        var diff = prime - value;
        var minBits = 2048 - 64;
        if (diff < 0 || value.GetBitLength() < minBits || (value.GetBitLength() + 7) / 8 > 256)
            throw new AdapterNetworkException("g_b خارج از محدودهٔ ایمن است.");
    }
}
