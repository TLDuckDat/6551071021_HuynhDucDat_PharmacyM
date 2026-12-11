using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PharmacyManagement.Data.Repositories;
using PharmacyManagement.DTOs;
using PharmacyManagement.Models;

namespace PharmacyManagement.Services;

/// <summary>
/// Kiểm tra trùng lặp hoạt chất và tương tác thuốc bất lợi hai chiều trong giỏ hàng POS (BR-05).
/// </summary>
public class InteractionCheckerService
{
    private static readonly char[] IngredientSeparators = { '+', ',', '/', ';' };
    private readonly InteractionRepository _interactionRepository;

    public InteractionCheckerService(InteractionRepository interactionRepository)
    {
        _interactionRepository = interactionRepository;
    }

    public sealed record CartMedicineInfo(int MedicineId, string MedicineName, string ActiveIngredient);

    /// <summary>Kiểm tra toàn bộ danh sách thuốc trong giỏ dựa trên bảng DrugInteractions trong SQLite</summary>
    public async Task<List<InteractionWarningDto>> CheckCartAsync(IReadOnlyList<CartMedicineInfo> cartItems)
    {
        if (cartItems.Count < 2) return new List<InteractionWarningDto>();

        var rules = (await _interactionRepository.GetAllAsync()).ToList();
        return Evaluate(cartItems, rules);
    }

    /// <summary>Hàm đánh giá tương tác & trùng hoạt chất thuần (dùng chung cho runtime và Unit Test)</summary>
    public List<InteractionWarningDto> Evaluate(
        IReadOnlyList<CartMedicineInfo> cartItems,
        IReadOnlyList<DrugInteraction> rules)
    {
        var warnings = new List<InteractionWarningDto>();
        if (cartItems.Count < 2) return warnings;

        // Gom theo từng mặt hàng thuốc duy nhất trong giỏ
        var distinctMeds = cartItems
            .GroupBy(m => m.MedicineId)
            .Select(g => g.First())
            .ToList();

        if (distinctMeds.Count < 2) return warnings;

        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < distinctMeds.Count; i++)
        {
            for (int j = i + 1; j < distinctMeds.Count; j++)
            {
                var medA = distinctMeds[i];
                var medB = distinctMeds[j];

                var tokensA = ExtractNormalizedTokens(medA.ActiveIngredient);
                var tokensB = ExtractNormalizedTokens(medB.ActiveIngredient);

                // (1) Kiểm tra trùng lặp hoạt chất chính giữa 2 mặt hàng khác nhau để tránh quá liều
                var sharedIngredients = tokensA.Intersect(tokensB, StringComparer.OrdinalIgnoreCase).ToList();
                foreach (var shared in sharedIngredients)
                {
                    var key = $"DUP|{shared}";
                    if (seenKeys.Add(key))
                    {
                        warnings.Add(new InteractionWarningDto(
                            Severity: "Major",
                            IsDuplicateIngredient: true,
                            Title: $"TRÙNG HOẠT CHẤT ({shared.ToUpperInvariant()})",
                            Message: $"{medA.MedicineName} và {medB.MedicineName} cùng chứa hoạt chất '{shared}'. Nguy cơ quá liều — dược sĩ cần tư vấn lại bệnh nhân.",
                            IngredientA: medA.MedicineName,
                            IngredientB: medB.MedicineName));
                    }
                }

                // Tập khóa so khớp luật gồm hoạt chất đã chuẩn hóa + tên biệt dược chuẩn hóa
                var matchSetA = BuildMatchSet(medA, tokensA);
                var matchSetB = BuildMatchSet(medB, tokensB);

                // (2) Đối chiếu bảng DrugInteractions theo cả hai chiều (A-B và B-A)
                foreach (var rule in rules)
                {
                    var ruleA = Normalize(rule.IngredientA);
                    var ruleB = Normalize(rule.IngredientB);
                    if (string.IsNullOrEmpty(ruleA) || string.IsNullOrEmpty(ruleB)) continue;

                    bool matched = (MatchesToken(matchSetA, ruleA) && MatchesToken(matchSetB, ruleB))
                                   || (MatchesToken(matchSetA, ruleB) && MatchesToken(matchSetB, ruleA));

                    if (!matched) continue;

                    var pairKey = string.CompareOrdinal(ruleA, ruleB) <= 0
                        ? $"RULE|{ruleA}|{ruleB}"
                        : $"RULE|{ruleB}|{ruleA}";

                    if (seenKeys.Add(pairKey))
                    {
                        var isMajor = string.Equals(rule.Severity, "Major", StringComparison.OrdinalIgnoreCase);
                        warnings.Add(new InteractionWarningDto(
                            Severity: isMajor ? "Major" : "Moderate",
                            IsDuplicateIngredient: false,
                            Title: isMajor
                                ? $"TƯƠNG TÁC NGUY HIỂM (MAJOR): {rule.IngredientA} + {rule.IngredientB}"
                                : $"CẢNH BÁO TƯƠNG TÁC (MODERATE): {rule.IngredientA} + {rule.IngredientB}",
                            Message: $"{medA.MedicineName} ↔ {medB.MedicineName}: {rule.WarningMessage}",
                            IngredientA: rule.IngredientA,
                            IngredientB: rule.IngredientB));
                    }
                }
            }
        }

        // Ưu tiên hiển thị mức Major (Đỏ) trước Moderate (Cam)
        return warnings
            .OrderByDescending(w => string.Equals(w.Severity, "Major", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(w => w.IsDuplicateIngredient)
            .ToList();
    }

    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        return string.Join(' ', text.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .ToLowerInvariant();
    }

    private static List<string> ExtractNormalizedTokens(string? activeIngredient)
    {
        if (string.IsNullOrWhiteSpace(activeIngredient)) return new List<string>();
        return activeIngredient
            .Split(IngredientSeparators, StringSplitOptions.RemoveEmptyEntries)
            .Select(Normalize)
            .Where(t => !string.IsNullOrEmpty(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static HashSet<string> BuildMatchSet(CartMedicineInfo med, List<string> ingredientTokens)
    {
        var set = new HashSet<string>(ingredientTokens, StringComparer.OrdinalIgnoreCase);
        var fullIngredient = Normalize(med.ActiveIngredient);
        var fullName = Normalize(med.MedicineName);
        if (!string.IsNullOrEmpty(fullIngredient)) set.Add(fullIngredient);
        if (!string.IsNullOrEmpty(fullName)) set.Add(fullName);
        return set;
    }

    private static bool MatchesToken(HashSet<string> candidateTokens, string ruleTerm)
    {
        if (candidateTokens.Contains(ruleTerm)) return true;

        // Cho phép khớp khi tên biệt dược/hoạt chất chứa cụm hoạt chất trong luật (VD: "paracetamol 500mg" chứa "paracetamol")
        foreach (var token in candidateTokens)
        {
            if (token.Contains(ruleTerm, StringComparison.OrdinalIgnoreCase)
                || ruleTerm.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
