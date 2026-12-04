# Tutorial: executar o sistema localmente

Este tutorial inicia o backend e o mural na mesma máquina, usando `localhost`. A interface é servida pelo Live Server do VS Code e consulta a API local.

## Requisitos

- Windows com .NET SDK 8 instalado.
- Node.js e npm.
- Visual Studio Code com a extensão Live Server.
- SQL Server LocalDB (`MSSQLLocalDB`) ou outra instância SQL Server acessível.
- SQL Server Management Studio (SSMS) para executar os scripts SQL.

Para conferir .NET e Node.js:

```powershell
dotnet --version
node --version
npm --version
```

## 1. Preparar o banco

A connection string padrão em `BACKEND\SistemaEnsalamento\SistemaEnsalamento\appsettings.json` usa:

```text
Server=(localdb)\MSSQLLocalDB;Database=EnsalamentoDB;Trusted_Connection=True;TrustServerCertificate=True
```

Com o LocalDB instalado, conecte o SSMS a `(localdb)\MSSQLLocalDB`.

### Banco novo

1. Abra e execute `BANCO\script.sql.txt` no SSMS **uma única vez**, para criar o banco e as tabelas.
2. Execute `BANCO\dados-teste.sql` para inserir os dados fictícios de demonstração.
   Esse script também configura os turnos da manhã, tarde e noite.

O script de criação verifica se o banco existe, mas cria as tabelas sem verificações. Portanto, execute-o somente quando o banco ainda não tiver essas tabelas.

### Banco já existente

- Se o banco ainda usa o esquema inicial, revise e execute `BANCO\atualizar-ensalamento.sql`.
- Se já possui `Alocacoes.Turno`, `Alocacoes.DataAula`, `HorariosSlots` e as tabelas de equipamentos, não execute a migração sem antes confirmar que ainda faltam alterações.
- Execute `BANCO\adicionar-turnos-tarde-noite.sql` para configurar os horários padrão da tarde (13h–17h) e da noite (18h–22h). O script pode ser executado novamente sem duplicar slots.
- Se os dados foram inseridos pela versão antiga da carga, execute `BANCO\renomear-dados-teste.sql` para atualizá-los.

Os dados de demonstração usam o período de **03/12/2026 a 11/12/2026**. Para testar em outra data, atualize esse intervalo em `BANCO\dados-teste.sql` e execute a carga.

Se estiver usando outra instância do SQL Server, ajuste a connection string em `appsettings.json` ou em `appsettings.Development.json`. Não coloque senhas reais em arquivos versionados.

## 2. Iniciar o backend

Abra um PowerShell na raiz do repositório e execute:

```powershell
Set-Location .\BACKEND\SistemaEnsalamento\SistemaEnsalamento
dotnet restore
dotnet run --launch-profile http
```

Mantenha esse terminal aberto. O perfil `http` usa `http://localhost:5143`; a documentação Swagger fica em `http://localhost:5143/swagger`.

Se a API indicar erro de conexão com o banco, confirme que o SQL Server está ativo, que `EnsalamentoDB` existe e que a connection string aponta para a instância correta.

## 3. Abrir o frontend com Live Server

Abra **outro** PowerShell na raiz do repositório e instale as dependências locais do frontend:

```powershell
Set-Location .\FRONTEND\ensalamento-mural
npm ci
```

No VS Code, abra `FRONTEND\ensalamento-mural\index.html`, clique com o botão direito e escolha **Open with Live Server**. O Live Server abrirá a interface no navegador; use o endereço mostrado pelo VS Code (normalmente `http://127.0.0.1:5500/...`).

`npm ci` só precisa ser executado novamente quando as dependências mudarem ou após clonar o repositório.

O frontend conecta automaticamente à API em `http://localhost:5143` e carrega as turmas, aulas e avisos. O endereço é definido na configuração do frontend, não editável pela interface.

## 4. Fazer um teste

1. Confirme que o mural indica conexão com a API.
2. Clique em **Cadastrar nova turma** para abrir a tela de informações. Informe curso, turno, quantidade de alunos e período; o código será gerado automaticamente ao salvar. Os turnos da manhã, tarde e noite aparecem quando seus horários estão configurados na API.
3. Consulte a aula inicial da turma de demonstração nos filtros de data.
4. Escolha uma turma em **Gerar grade para turma** e clique em **Gerar grade**.
5. Observe as novas aulas, respeitando o bloqueio de ambiente e os requisitos de equipamento.
6. Use **Painel de salas** na navegação do mural para abrir a tela de exibição; ela atualiza em tempo real e alterna páginas quando há muitas aulas. Opcionalmente, abra `index.html?turno=Manha&data=2026-12-04` para iniciar diretamente no painel com filtros.
7. Confira o resumo de **Pendências** para turmas sem aulas no período e aulas sem docente ou ambiente.

Para testar avisos em tempo real, publique um aviso pela API enquanto o mural estiver aberto. Inserir um aviso diretamente no SQL não envia um evento SignalR; ele só aparece após recarregar ou atualizar os dados.

## Encerrar e solucionar problemas

- Para parar os servidores, encerre o Live Server pelo botão **Port: ...** do VS Code e pressione `Ctrl+C` no terminal do backend.
- Se a página do Live Server não abrir, confirme que a extensão está instalada e que o `index.html` foi aberto com **Open with Live Server**.
- Se `localhost:5143` recusar conexão, inicie o backend e confirme o perfil `http`.
- Se a API redirecionar para HTTPS, use o perfil `http` acima. O endereço da API no frontend é fixo em `http://localhost:5143`.
- Se a página abrir sem aulas, confirme que a carga fictícia foi executada e ajuste o filtro para o período dos dados.

Este roteiro é para desenvolvimento e testes, não para publicar o sistema na internet.
