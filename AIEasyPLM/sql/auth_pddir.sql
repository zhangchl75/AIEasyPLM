-- 文件夹权限 AUTH 记录（第一行"文件夹权限"节点使用的权限码）
INSERT INTO `auth` (`AuthCode`, `AuthName`, `MenuName`, `AuthType`, `State`, `Remark`)
SELECT CONCAT('FolderAuthority_', t.DicCode), CONCAT('文件夹权限_', t.DicName), 'PDDIR', t.DicCode, 1, NULL
FROM ADIC t
WHERE t.DicClass = '权限类型' AND t.IsUse = 1
ON DUPLICATE KEY UPDATE AuthName = VALUES(AuthName);
