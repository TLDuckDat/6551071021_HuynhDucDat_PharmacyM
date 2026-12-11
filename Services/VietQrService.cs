using System;
using System.Globalization;
using System.IO;
using System.Text;
using Avalonia.Media.Imaging;
using QRCoder;

namespace PharmacyManagement.Services;

/// <summary>
/// Sinh mã VietQR động chuẩn EMVCo (NAPAS 247) kèm CRC-16/CCITT-FALSE và chuyển sang Avalonia Bitmap (FR-03.06).
/// Tài khoản thụ hưởng mặc định: Vietcombank (BIN 970436) - 1023686467 - HUYNH DUC DAT.
/// </summary>
public class VietQrService
{
    public string BankName { get; } = "Vietcombank";
    public string BankBin { get; } = "970436";
    public string AccountNumber { get; } = "1023686467";
    public string AccountHolderName { get; } = "HUYNH DUC DAT";

    /// <summary>Tạo chuỗi dữ liệu EMVCo VietQR chuẩn NAPAS 247 có CRC16 hợp lệ</summary>
    public string BuildEmvCoPayload(long amountVnd, string transferNote)
    {
        var cleanNote = SanitizeAscii(transferNote, maxLength: 50);

        // Tag 38: Merchant Account Information (VietQR / NAPAS 247)
        // - 00: GUID NAPAS = A000000727
        // - 01: Tổ chức thụ hưởng (00 = Bank BIN 6 số, 01 = Số tài khoản)
        // - 02: Mã dịch vụ chuyển nhanh 24/7 tới tài khoản = QRIBFTTA
        var beneficiaryInfo = Tlv("00", BankBin) + Tlv("01", AccountNumber);
        var merchantAccount = Tlv("00", "A000000727")
                              + Tlv("01", beneficiaryInfo)
                              + Tlv("02", "QRIBFTTA");

        var sb = new StringBuilder();
        sb.Append(Tlv("00", "01")); // Payload Format Indicator
        sb.Append(Tlv("01", amountVnd > 0 ? "12" : "11")); // 12 = QR động có số tiền
        sb.Append(Tlv("38", merchantAccount));
        sb.Append(Tlv("53", "704")); // VND (ISO 4217)

        if (amountVnd > 0)
        {
            sb.Append(Tlv("54", amountVnd.ToString(CultureInfo.InvariantCulture)));
        }

        sb.Append(Tlv("58", "VN")); // Country Code

        if (!string.IsNullOrEmpty(cleanNote))
        {
            // Tag 62 - Subtag 08: Purpose of Transaction (Nội dung chuyển khoản)
            sb.Append(Tlv("62", Tlv("08", cleanNote)));
        }

        // Tag 63: CRC16-CCITT-FALSE tính trên toàn bộ chuỗi cộng thêm "6304"
        var payloadWithoutCrc = sb.ToString() + "6304";
        var crc = ComputeCrc16CcittFalse(Encoding.ASCII.GetBytes(payloadWithoutCrc));
        return payloadWithoutCrc + crc.ToString("X4", CultureInfo.InvariantCulture);
    }

    /// <summary>Chuyển đổi chuỗi EMVCo VietQR sang Avalonia Bitmap để hiển thị trực tiếp trên POS</summary>
    public Bitmap? GenerateQrBitmap(long amountVnd, string transferNote, int pixelsPerModule = 8)
    {
        if (amountVnd <= 0) return null;

        var payload = BuildEmvCoPayload(amountVnd, transferNote);
        using var generator = new QRCodeGenerator();
        using var qrData = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        using var pngQr = new PngByteQRCode(qrData);
        byte[] pngBytes = pngQr.GetGraphic(pixelsPerModule);
        using var ms = new MemoryStream(pngBytes);
        return new Bitmap(ms);
    }

    private static string Tlv(string tag, string value)
    {
        return $"{tag}{value.Length:D2}{value}";
    }

    /// <summary>Tính mã kiểm lỗi CRC-16/CCITT-FALSE (Poly 0x1021, Init 0xFFFF) theo chuẩn EMVCo</summary>
    public static ushort ComputeCrc16CcittFalse(byte[] bytes)
    {
        ushort crc = 0xFFFF;
        foreach (byte b in bytes)
        {
            crc ^= (ushort)(b << 8);
            for (int i = 0; i < 8; i++)
            {
                crc = (crc & 0x8000) != 0
                    ? (ushort)((crc << 1) ^ 0x1021)
                    : (ushort)(crc << 1);
            }
        }
        return crc;
    }

    private static string SanitizeAscii(string? input, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;

        var decomposed = input.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);

        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;

            char mapped = c switch
            {
                'đ' => 'd',
                'Đ' => 'D',
                _ => c
            };

            if ((mapped >= 'A' && mapped <= 'Z')
                || (mapped >= 'a' && mapped <= 'z')
                || (mapped >= '0' && mapped <= '9')
                || mapped == ' ' || mapped == '-' || mapped == '_')
            {
                sb.Append(mapped);
            }
        }

        var result = sb.ToString().Trim();
        return result.Length > maxLength ? result[..maxLength] : result;
    }
}
