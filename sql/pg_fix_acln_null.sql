-- =====================================================================
-- PostgreSQL 迁移修复 3：修复 acln 中 tablename 为 NULL 的脏数据
-- 背景：MySQL → PostgreSQL 迁移后 acln 有 7 行 tablename 为 NULL
--       （ID 均为 "PDDIROBJVIEW xxx"），导致 table-config 自动补列
--       去重失效，插入重复主键报 23505。
-- 用法：psql -U postgres -d aiplm -f pg_fix_acln_null.sql
-- 说明：ID 格式固定为 "{tablename} {columnname}"，从 ID 前缀回填。
-- =====================================================================
UPDATE acln
SET tablename = split_part("ID", ' ', 1)
WHERE tablename IS NULL;
