/*
Execute este script no SQL Server Management Studio como administrador
do servidor (por exemplo, outro usuario com acesso sysadmin).

Ele cria o login Windows informado e concede acesso ao banco
EnsalamentoDB. Por padrao, usa o usuario que executa o script.

Para informar outro usuario no sqlcmd, altere o valor de @LoginName.
Exemplo: LABFIES\OutroUsuario
*/

SET NOCOUNT ON;
GO

DECLARE @LoginName NVARCHAR(128) = N'LABFIES\Tarde.Cetafaju';

IF @LoginName IS NULL OR LTRIM(RTRIM(@LoginName)) = N''
    THROW 51010, N'Informe um login Windows valido.', 1;

IF DB_ID(N'EnsalamentoDB') IS NULL
    THROW 51011, N'O banco EnsalamentoDB nao existe. Execute primeiro EnsalamentoDB.sql.', 1;

IF NOT EXISTS (
    SELECT 1
    FROM sys.server_principals
    WHERE name = @LoginName
)
BEGIN
    DECLARE @CreateLoginSql NVARCHAR(MAX) =
        N'CREATE LOGIN ' + QUOTENAME(@LoginName) + N' FROM WINDOWS;';
    EXEC sys.sp_executesql @CreateLoginSql;
END
GO

DECLARE @LoginName NVARCHAR(128) = N'LABFIES\Tarde.Cetafaju';

DECLARE @DatabaseSql NVARCHAR(MAX) =
    N'USE [EnsalamentoDB]; '
  + N'IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = @Name) '
  + N'BEGIN '
  + N'CREATE USER ' + QUOTENAME(@LoginName) + N' FOR LOGIN ' + QUOTENAME(@LoginName) + N'; '
  + N'END; '
  + N'IF IS_ROLEMEMBER(''db_owner'', @Name) = 0 '
  + N'BEGIN '
  + N'ALTER ROLE [db_owner] ADD MEMBER ' + QUOTENAME(@LoginName) + N'; '
  + N'END;';

EXEC sys.sp_executesql
    @DatabaseSql,
    N'@Name NVARCHAR(128)',
    @Name = @LoginName;
GO

SELECT name, state_desc, user_access_desc
FROM sys.databases
WHERE name = N'EnsalamentoDB';
GO
