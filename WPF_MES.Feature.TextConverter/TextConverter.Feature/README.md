# 文本转换插件

`WPF_MES.Feature.TextConverter` 是一个主程序功能插件，挂载位置：

```text
P13程序执行 / 文本转换
```

## 界面

- 左侧：输入文本
- 右侧：显示转换结果
- 顶部：功能下拉框、SQL 字段输入（第三个功能显示）、移除内容输入（第四个功能显示）、转换、复制结果、清空

## 已实现功能

### 按空格和换行拆分并排序

- 按空白字符拆分，包括空格、Tab、回车和换行
- 去除空项和首尾空白
- 忽略大小写去重，保留首次出现的原始写法
- 按升序排列，忽略大小写，中文使用当前区域排序规则
- 每行输出一项

示例：

```text
输入：
B a  c
a
A

输出：
a
B
c
```

### 连续编号合并

- 输入支持空格、换行、Tab、中英文逗号、中英文分号分隔
- 去空项、忽略大小写去重
- 按“前缀 + 尾部数字”升序排序
- 同前缀且尾部数字连续的编号合并为 `起始-结束`
- 不连续编号保留原值
- 每行输出一项

示例：

```text
输入：
26G00124 26G00123
26G00126

输出：
26G00123-26G00124
26G00126
```

### 生成 SQL 条件

- 顶部显示“字段”输入框，默认 `SN`，可填写 `S.SERIAL_NUMBER` 等字段
- 连续编号段生成 `字段 BETWEEN '起始' AND '结束'`
- 只有一个零散编号时生成 `字段 = '编号'`
- 有多个零散编号时生成 `字段 IN ('编号1', '编号2')`
- 多个区间/条件之间用 `OR` 连接
- 输出仅为 WHERE 后的条件表达式

示例：

```text
输入：
26G00123 26G00124 26G00126 26G00128

字段：
SN

输出：
SN BETWEEN '26G00123' AND '26G00124' OR SN IN ('26G00126', '26G00128')
```

> 字段名仅允许 `SN`、`S.SERIAL_NUMBER`、`SCHEMA.TABLE.COLUMN` 这类标识符格式。

### 移除指定字符/字符串

- 功能下拉框选择“移除指定字符/字符串”
- 顶部显示“移除”输入框
- 按字面匹配移除指定字符或字符串的全部出现
- 区分大小写，不按正则表达式解释
- 保留其他字符、空格和换行

示例：

```text
输入：
A'B'C

移除：
'

输出：
ABC
```

默认移除内容为 `'`，可修改为任意字符或字符串。移除内容为空时会提示输入。

### 存储过程转匿名块

- 功能下拉框选择“存储过程转匿名块”
- 纯文本处理，不连接数据库
- 将整段源码强制转为大写，包括字符串和注释内容
- 按 `BEGIN/END`、`IF`、`LOOP`、`CASE`、`EXCEPTION` 层级使用 TAB 缩进
- 整理 SQL 语句格式，按 `INTO`、`FROM`、`WHERE` 等关键字换行
- 存储过程参数声明为变量并初始化为 `NULL`
- 保留原过程的局部变量声明
- 在每个 `SELECT/FETCH/EXECUTE IMMEDIATE ... INTO` 语句后追加：
  ```sql
  DBMS_OUTPUT.PUT_LINE('变量名=' || 变量名);
  ```
  便于逐步查看 `INTO` 后的变量值

示例输入：

```sql
CREATE OR REPLACE PROCEDURE SAJET.TEST_PROC (
    TREV IN VARCHAR2,
    TRES OUT VARCHAR2
) AS
    V_QTY NUMBER;
BEGIN
    SELECT QTY INTO V_QTY FROM SAJET.SAMPLE_TABLE WHERE SN = TREV;
    TRES := 'OK';
END;
```

示例输出：

```sql
DECLARE
	TREV VARCHAR2 := NULL;
	TRES VARCHAR2 := NULL;
	V_QTY NUMBER;
BEGIN
	DBMS_OUTPUT.ENABLE;
	SELECT QTY
	INTO V_QTY
	FROM SAJET.SAMPLE_TABLE
	WHERE SN = TREV;
	DBMS_OUTPUT.PUT_LINE('V_QTY=' || V_QTY);
	TRES := 'OK';
END;
/
```

> 该转换用于生成调试文本，不会自动补齐表结构、字段类型或测试参数值。

## 扩展方式

新增功能时：

1. 在 `Models/TextConversionMode.cs` 添加枚举值
2. 在 `ViewModels/TextConverterViewModel.Options` 添加下拉选项
3. 在 `Services/TextConversionService.Convert` 的 `switch` 中添加对应处理方法

## 构建

```powershell
.\build.ps1
.\build.ps1 TextConverter.Feature
.\release.ps1
.\release.ps1 TextConverter.Feature
```
