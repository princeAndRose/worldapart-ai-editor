# SillyTavern 文件交换

## 角色卡

在人物库点进目标人物，先选语言，再点“导入角色卡”。支持 V1、V2、V3 的常用 JSON 字段与 PNG tEXt 中的 chara、ccv3，优先读取 ccv3。导入前可选字段并核对原文。描述 description 和场景 scenario 合并为背景，性格 personality 和可选的示例对白 mes_example 合并为说话风格。仅背景人物不会增加新字段。{{char}} 替换为目标名，其他宏按文字保留。原卡不被修改。

不替换头像、姓名、事件、开场白、系统指令或关系。不执行脚本。内嵌 character_book 可单独勾选，追加到全局世界书草稿，默认不勾选。人物需保存游戏补丁并重启，世界书须另行保存。导出为 V2 JSON，有肖像时也能导出带角色信息的 PNG。导出只取当前语言的姓名、背景和说话风格，不包含密钥、聊天、其他原卡字段或世界书。

## 世界书

世界书页面可导入独立 entries 对象、条目数组、角色卡内嵌世界书。预览后追加，不按名称覆盖。支持主要关键词、次要关键词的四种组合、区分大小写、常驻、停用、顺序及正文。导入后默认检查最后一条玩家消息，按本工具的优先级、字符预算及插入位置执行。请用“试匹配”检查实际结果。

不模拟完整的酒馆上下文、递归、脚本、概率、分组或位置语义。识别出的不兼容条件会在预览中提示并停用，请特别核对包含宏、正则、自定义扩展及角色过滤的条目。每次最多 300 条，超长或无效数据整批拒绝。导出为独立世界书 JSON。含本工具独有的系统匹配、全关键词或近四条条件时，导出条目默认停用，worldApart 附加数据保留条件。再次导入仍需手动启用。

参考 [角色卡 V2](https://github.com/malfoyslastname/character-card-spec-v2/blob/main/spec_v2.md)、[V3](https://github.com/kwaroran/character-card-spec-v3/blob/main/SPEC_V3.md)、[PNG 解析器](https://github.com/SillyTavern/SillyTavern/blob/release/src/character-card-parser.js) 和 [世界书实现](https://github.com/SillyTavern/SillyTavern/blob/release/public/scripts/world-info.js)。
