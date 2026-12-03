// Chinese presentation for Project Mandy. Keep the original action IDs and diagnostic protocol.
#pragma once
#include <algorithm>
#include <iterator>
#include <string>
#include <string_view>

namespace mandy::zh_cn {
struct Entry { std::string_view en, zh; };
inline constexpr Entry text_table[] = {
#include "ui_zh_cn_entries.inc"
};

inline std::string_view lookup(std::string_view source) {
    const auto found = std::lower_bound(std::begin(text_table), std::end(text_table), source,
        [](const Entry& entry, std::string_view value) { return entry.en < value; });
    return found != std::end(text_table) && found->en == source ? found->zh : source;
}

inline std::string page_title(std::string_view page, std::string_view title) {
    static constexpr Entry pages[] = {
        {"wardrobe_more","衣柜 · 换装方案"},{"wardrobe_report","衣柜 · 目录状态"},
        {"weapons.advanced","武器 · 高级"},{"armor.clothing","护甲 · 服装"},
        {"inspection","存档 · 检查结果"}
    };
    for (const auto& entry : pages) if (page == entry.en) return std::string(entry.zh);
    return std::string(lookup(title));
}

inline std::string localized(std::string_view value) {
    const auto direct = lookup(value);
    if (direct != value || value.empty()) return std::string(direct);
    if (value.starts_with("Opened ")) {
        static constexpr Entry pages[] = {
            {"root","主菜单"},{"character","角色"},{"wardrobe","衣柜"},{"wardrobe_more","换装方案"},
            {"wardrobe_report","目录状态"},{"player","玩家"},{"weapons","武器与护甲"},{"vehicle","载具"},
            {"teleport","传送"},{"world","世界"},{"tools","工具"},{"character_lab","角色高级选项"},
            {"teleport_coords","坐标"},{"diagnostics","设置与诊断"},{"wanted","通缉等级"},
            {"saves","存档工具"},{"progress","进度研究"},{"armor","防弹护甲"},{"about","关于"},
            {"weapons.advanced","武器高级选项"},{"armor.clothing","护甲服装"},{"inspection","存档检查"}
        };
        const auto id = value.substr(7);
        for (const auto& page : pages) if (id == page.en) return "已打开" + std::string(page.zh);
    }
    static constexpr Entry prefixes[] = {
        {"Category: ","类别："},{"Item: ","服装："},{"Unidentified ","未识别的"},
        {"Missing native: ","缺少游戏接口："},{"Health readback: ","当前生命值："},
        {"Wanted cap readback: ","通缉等级上限："},{"Wanted readback: ","当前通缉等级："},
        {"Wardrobe reply refused: ","衣柜请求被拒绝："},{"Mandy preset requires Lucia; current persona ","曼迪预设需要露西亚，当前角色编号 "},
        {"Skin diagnostic requires logical Lucia; current persona ","此诊断需要露西亚，当前角色编号 "},
        {"Mandy-with-clothes candidate: ","保留原服装的曼迪换装："}
    };
    static constexpr Entry endings[] = {
        {" [identity protected]","（身份部件受保护）"},{" [unclassified]","（未分类）"},
        {" [compatibility unverified]","（兼容性待确认）"}
    };
    for (const auto& part : prefixes) {
        if (!value.starts_with(part.en)) continue;
        auto rest = value.substr(part.en.size());
        std::string_view ending;
        for (const auto& tag : endings) if (rest.ends_with(tag.en)) {
            rest.remove_suffix(tag.en.size()); ending = tag.zh; break;
        }
        return std::string(part.zh) + std::string(lookup(rest)) + std::string(ending);
    }
    return std::string(value); // Preserve exact model names, unknown diagnostic details and numeric readbacks.
}

// The original layout budgets columns for Latin text. Keep complete UTF-8 characters;
// count a CJK character as two columns so the value column stays clear.
inline std::string fit(std::string_view text, std::size_t columns) {
    std::size_t cells = 0, at = 0, cut = 0;
    while (at < text.size()) {
        const auto first = static_cast<unsigned char>(text[at]);
        const auto width = first < 0x80 ? 1u : first < 0xe0 ? 2u : first < 0xf0 ? 3u : 4u;
        if (at + width > text.size()) break;
        const auto step = width >= 3 ? 2u : 1u;
        if (cells + step > columns) break;
        cells += step;
        at += width;
        if (cells + 2 <= columns) cut = at;
    }
    if (at == text.size()) return std::string(text);
    return columns >= 2 ? std::string(text.substr(0, cut)) + "…" : std::string{};
}
} // namespace mandy::zh_cn
