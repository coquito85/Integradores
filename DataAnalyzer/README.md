# DataAnalyzer

Janela WinForms fina + WebView2 + interface HTML/CSS/JS (mesma arquitetura do GeneratorJS).
Esta é a antiga "DataAnalyzer.Integrador", agora dentro do projeto DataAnalyzer.

## Estrutura
Tudo passa pelo `ProcessoController` (projeto ExecutorService): a interface só traduz JSON.
```
DataAnalyzer/                         (este projeto: só interface)
  Program.cs / MainForm.cs            host WebView2 (https://app.local -> wwwroot)
  Services/WebBridge.cs               ponte JS<->C#: despacha as ações para o ProcessoController
  wwwroot/                            UI: index.html, css/app.css, js/bridge.js, js/app.js
ExecutorService/                      (regra do processo)
  Controller/ProcessoController.cs    ponto único: cadastros, teste de conexão, prévia, execução, destino, cancelar, histórico
  Processo/SourceReader.cs            leitores: Banco, Excel, CSV, TXT, JSON, XML  +  FabricaConexao
  Processo/Pipeline.cs                correções (10 regras) + remoção de duplicados + CUBO
  Processo/DestinationWriter.cs       gravação: Banco (append/replace/upsert), Excel, CSV, TXT, JSON, XML
  Processo/JsonList.cs, Segredos.cs   persistência em %AppData%\BetaAnalytics\DataAnalyzer e senhas (DPAPI)
ReferenciaStandard/Helpers/           (formato dos arquivos: o ExecutorService decide quando ler/gravar, os helpers sabem como)
  JsonHelper.cs                       LerRegistros / GravarRegistros / NoParaTexto (origem e destino JSON), lista de cadastros, id
  XmlHelper.Registros.cs              LerRegistros / GravarRegistros (origem e destino XML)
```

## Dependências
`DataAnalyzer` referencia o `ExecutorService`, que referencia o `ReferenciaFactory`, que fornece: drivers e strings de conexão (SQL Server, PostgreSQL, MySQL,
Oracle, Firebird, SQLite, Access), dialetos SQL (aspas/marcadores de parâmetro), `SecretBox` e ClosedXML (Excel).
O único pacote próprio é o `Microsoft.Web.WebView2`.

## Rodar
1. Abrir/rodar o projeto `DataAnalyzer` (precisa do WebView2 Runtime).
2. **Só a interface, sem C#**: abra `wwwroot/index.html` no navegador — modo DEMONSTRAÇÃO (dados fictícios).
3. Debug da UI: com o debugger anexado, F12 abre o DevTools do WebView2.

## Gravação no destino
- **Banco**: cria a tabela (colunas de texto) se não existir; casa colunas por nome; converte cada valor para o
  tipo da coluna de destino (formato invariável: números `1234.50`, datas `yyyy-MM-dd`).
  - *Adicionar*: insere, confirmando a cada lote. *Substituir*: `DELETE` + insere na mesma transação (atômico).
  - *Atualizar/Inserir*: `UPDATE ... WHERE chave`; se nenhuma linha for afetada, `INSERT`. Informe a(s) coluna(s)-chave.
- **Excel / CSV / TXT / JSON / XML**: `arquivo` da conexão é o arquivo de saída ("Novo" cria um arquivo novo).
  Adicionar acrescenta ao final; Substituir regrava. Excel usa a aba informada (padrão "Dados").
- **Dados e cubo** no mesmo destino: o cubo vai para `tabela_CUBO` / `aba_CUBO` / `arquivo_cubo.ext`.

## Contrato da ponte
JS→C#: `{ id, action, payload }` · C#→JS: `{ id, ok, data|error }` ou `{ event, data }`.
Ações: app.info, processos.{list,save,delete}, conexoes.{list,save,delete,test},
dialog.{arquivo,salvar,pasta}, run.{preview,execute,cancel}, historico.{list,clear}.

## Limitações conhecidas
- A execução completa ainda carrega toda a origem em memória (sem streaming).
- Access 64-bit exige o driver ACE instalado (ou rodar em x86).
- O código C# foi escrito sem poder compilar o projeto Windows completo no ambiente de criação
  (WebView2/WinForms/NuGet indisponíveis): pode haver ajustes de compilação.
