BEGIN;

-- 备份
CREATE TABLE IF NOT EXISTS ddtp_typpic_backup AS
SELECT "FileTypeCode", "TypPic" FROM ddtp
WHERE "TypPic" IS NOT NULL AND length("TypPic") > 0;

-- 修复：仅转换 hex-as-text 的记录（SLDASM 已是正确二进制，跳过）
-- 判断标准：正确 PNG 头 = \x89504e47，正确 JPEG 头 = \xffd8，hex-as-text 头 = 0x38('8')
UPDATE ddtp
SET "TypPic" = decode(convert_from("TypPic", 'LATIN1'), 'hex')
WHERE "TypPic" IS NOT NULL
  AND length("TypPic") > 0
  AND substring("TypPic", 1, 2) NOT IN ('\x8950'::bytea, '\xffd8'::bytea);

-- 验证
SELECT "FileTypeCode", "Suffix",
       length("TypPic") as corrected_len,
       encode(substring("TypPic", 1, 4), 'hex') as magic_bytes,
       CASE
           WHEN substring("TypPic", 1, 4) = '\x89504e47'::bytea THEN 'PNG ✓'
           WHEN substring("TypPic", 1, 4)::text LIKE 'ffd8%' THEN 'JPEG ✓'
           ELSE 'OTHER'
       END as validation
FROM ddtp
WHERE "TypPic" IS NOT NULL AND length("TypPic") > 0
ORDER BY "FileTypeCode";

COMMIT;
