# Demo: Processamento Síncrono x Assíncrono

Demo prático em **.NET 8** mostrando a diferença entre processar uma operação demorada de forma **síncrona** (segurando a requisição HTTP) versus **assíncrona** (publicando em fila no RabbitMQ e processando em background com um Worker).

O cenário simula o processamento de uma **licitação com 100 itens**, onde cada item demora alguns milissegundos para ser processado — tempo suficiente para a UI travar no fluxo síncrono e para ficar evidente o ganho de UX no fluxo assíncrono.

---

## O que o demo mostra

A página inicial (`wwwroot/index.html`) tem três botões, cada um disparando um cenário diferente:

| Cenário | Endpoint | O que acontece |
|---|---|---|
| **Síncrono** | `POST /api/licitacoes/sincrono` | Front faz um `XMLHttpRequest` **bloqueante** (3º parâmetro `false`). A UI **trava** até o servidor terminar de processar os 100 itens. Ilustra o problema clássico do request longo. |
| **Síncrono com erro** | `POST /api/licitacoes/sincrono-erro` | Mesmo do anterior, mas no item 40 o servidor retorna HTTP 500. Usuário esperou em vão e ainda precisa refazer (com risco de duplicidade). |
| **Assíncrono** | `POST /api/licitacoes/assinc` | API cria um `Processo`, **publica** mensagem na fila RabbitMQ e responde **202 Accepted** imediatamente. A UI faz polling em `GET /api/processos/{id}` e mostra **barra de progresso**, status e tentativa. |

No fluxo assíncrono, a opção **"Simular falha na 1ª tentativa"** força o consumer a lançar exceção na primeira execução. O **MassTransit retry** entra em ação (2s, 5s, 10s) e a próxima tentativa conclui com sucesso — o usuário vê o `Tentativa` subir para `2` na UI sem precisar fazer nada.

---

## Arquitetura

```
┌──────────┐      POST /assinc       ┌──────────────┐    publish    ┌──────────┐
│  Front   │ ─────────────────────▶  │  API ASP.NET │ ───────────▶  │ RabbitMQ │
│  (HTML)  │ ◀─── 202 Accepted ───   │  (MassTransit)│              └────┬─────┘
└────┬─────┘                          └──────┬───────┘                    │ consume
     │ polling /api/processos/{id}            │ EF Core                   ▼
     ▼                                         ▼                    ┌──────────┐
┌──────────┐                              ┌─────────┐               │  Worker  │
│ progresso│                              │  MySQL  │ ◀─ EF Core ── │ (Consumer│
│ na tela  │                              └─────────┘               │  + retry)│
└──────────┘                                                        └──────────┘
```

### Projetos da solution

| Projeto | Responsabilidade |
|---|---|
| `demo.assincrono` | API ASP.NET Core (controllers, Swagger, página de demo em `wwwroot`) |
| `demo.assincrono.worker` | Worker Service que consome a fila `fila-processar-licitacao` |
| `demo.assincrono.data` | `DemoDbContext` (EF Core) e configuração das tabelas |
| `demo.assincrono.domain` | Entidades (`Licitacao`, `ItemLicitacao`, `Processo`) e o contrato da mensagem (`IniciarProcessamentoLicitacao`) |

> Observação: este é um **projeto de demonstração didática**, deliberadamente simples. Não segue Clean Architecture / DDD — o foco é deixar o fluxo síncrono x assíncrono o mais legível possível.

---

## Stack

- **.NET 8** (ASP.NET Core Web API + Worker Service)
- **MassTransit 8.5** + **RabbitMQ** (mensageria)
- **Entity Framework Core 8** + **Pomelo MySQL** (persistência)
- **Swagger** (documentação dos endpoints)
- HTML/JS puro no front (sem framework, para deixar o XHR síncrono visível)

---

## Como rodar

### Pré-requisitos

- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [Docker](https://www.docker.com/) (recomendado, para subir MySQL e RabbitMQ rapidamente) — ou MySQL 8 e RabbitMQ instalados localmente
- [EF Core CLI](https://learn.microsoft.com/ef/core/cli/dotnet) instalado globalmente:
  ```bash
  dotnet tool install --global dotnet-ef
  ```

---

### 1. Clonar o repositório

```bash
git clone https://github.com/<seu-usuario>/<nome-do-repo>.git
cd <nome-do-repo>
```

### 2. Subir RabbitMQ e MySQL (via Docker)

```bash
docker run -d --name rabbitmq-demo \
  -p 5672:5672 -p 15672:15672 \
  rabbitmq:3-management

docker run -d --name mysql-demo \
  -p 3306:3306 \
  -e MYSQL_ROOT_PASSWORD=root123 \
  -e MYSQL_DATABASE=demo_async \
  mysql:8
```

- RabbitMQ Management UI: <http://localhost:15672> (login: `guest` / `guest`)
- MySQL: `localhost:3306` (user `root` / senha `root123`)

> Ajuste a senha do MySQL conforme preferir — basta refletir o mesmo valor no passo seguinte.

### 3. Configurar as credenciais

Os `appsettings.json` da API e do Worker vêm com `Password=CHANGE_ME`. Substitua pela senha real do seu MySQL em **dois arquivos**:

- `demo.assincrono/appsettings.json`
- `demo.assincrono.worker/appsettings.json`

```json
"ConnectionStrings": {
  "MySql": "Server=localhost;Database=demo_async;User=root;Password=root123;TreatTinyAsBoolean=true;",
  "RabbitMq": "amqp://guest:guest@localhost:5672"
}
```

> **Alternativa segura (recomendada se for forkar o repo):** use [User Secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets), assim a senha real não fica no `appsettings.json`:
> ```bash
> dotnet user-secrets init --project demo.assincrono
> dotnet user-secrets set "ConnectionStrings:MySql" "Server=localhost;Database=demo_async;User=root;Password=root123;TreatTinyAsBoolean=true;" --project demo.assincrono
> # repita para o worker
> dotnet user-secrets init --project demo.assincrono.worker
> dotnet user-secrets set "ConnectionStrings:MySql" "Server=localhost;Database=demo_async;User=root;Password=root123;TreatTinyAsBoolean=true;" --project demo.assincrono.worker
> ```

### 4. Restaurar pacotes e compilar

```bash
dotnet restore
dotnet build
```

### 5. Aplicar as migrations

Cria o banco `demo_async` e as tabelas `licitacoes`, `itens_licitacao`, `processos`:

```bash
dotnet ef database update --project demo.assincrono.data --startup-project demo.assincrono
```

### 6. Subir API e Worker (em dois terminais)

**Terminal 1 — API:**
```bash
dotnet run --project demo.assincrono
```

**Terminal 2 — Worker:**
```bash
dotnet run --project demo.assincrono.worker
```

### 7. Abrir a página de demo

A porta da API aparece no terminal logo após `dotnet run` (algo como `https://localhost:7XXX`). Acesse:

- **Página do demo:** `https://localhost:{porta}/index.html`
- **Swagger:** `https://localhost:{porta}/swagger`
- **RabbitMQ UI:** <http://localhost:15672> (veja a fila `fila-processar-licitacao` recebendo mensagens)

### 8. Testar os cenários

Na página do demo:

1. Clique em **"Rodar SÍNCRONO"** → a UI **trava** até o servidor terminar (proposital).
2. Clique em **"Rodar SÍNCRONO COM ERRO"** → a UI trava e ao final retorna HTTP 500. Registro fica gravado parcialmente no banco.
3. Marque **"Simular falha na 1ª tentativa"** e clique em **"Rodar ASSÍNCRONO"** → resposta imediata, barra de progresso atualiza via polling, primeira tentativa falha, retry automático e a segunda tentativa conclui com sucesso.

Acompanhe os logs nos dois terminais para ver:
- Na API: `🟢 Processo criado ...`
- No Worker: `📩 Worker recebeu ...`, `💥 Falha simulada ...`, `⏳ Progresso ...`, `✅ Concluído ...`

---

### Parar tudo

```bash
# Ctrl+C nos dois terminais (API e Worker)
docker stop rabbitmq-demo mysql-demo
docker rm rabbitmq-demo mysql-demo   # opcional, se quiser remover os containers
```

---

### Troubleshooting

| Problema | Causa provável / solução |
|---|---|
| `Unable to connect to any of the specified MySQL hosts` | MySQL não subiu ou senha errada. Verifique `docker ps` e o `Password=` no `appsettings.json`. |
| `BrokerUnreachableException` | RabbitMQ não está acessível em `localhost:5672`. Verifique `docker ps`. |
| Worker recebe mensagem mas processo não atualiza | Worker está com connection string diferente da API. As duas precisam apontar para o **mesmo banco**. |
| `dotnet ef` não encontrado | Rode `dotnet tool install --global dotnet-ef`. |
| Mensagens travadas na fila `_error` | É o destino do MassTransit após esgotar os retries. Apague pela UI do RabbitMQ se precisar reprocessar. |

---

## Detalhes que valem destacar

- **Por que XHR síncrono no front?** Porque é a única forma de **realmente travar a UI** no navegador e tornar visível o problema do síncrono em uma demo. `fetch` resolveria via callback e esconderia o ponto.
- **Polling em vez de WebSocket / SignalR?** Para manter o demo simples. Em produção, SignalR seria a escolha natural para empurrar o progresso ao cliente.
- **Por que salvar a cada item no Worker?** Para o polling enxergar progresso suave. Em produção, salvaria em lote ou usaria um cache (Redis) com flush periódico.
- **Falha simulada no item 40 do síncrono-erro:** o registro fica gravado parcialmente no banco. É o cenário clássico onde refazer gera **duplicidade** — sem idempotência, o síncrono é frágil.
- **Retry no Worker:** configurado em `Program.cs` com `UseMessageRetry` (2s, 5s, 10s). Após esgotar, MassTransit move a mensagem para a fila `_error` automaticamente.

---

## Segurança das credenciais

Os `appsettings.json` versionados usam `Password=CHANGE_ME` como placeholder, então nenhuma senha real vai pro Git por engano. Para rodar localmente, prefira **User Secrets** (passo 3 acima) — assim sua senha real fica fora do diretório do projeto e nunca corre risco de ser commitada.

O `.gitignore` já cobre `bin/`, `obj/`, `.vs/`, `*.user` e arquivos `*.local.json` / `secrets.json`.

---

## Licença

MIT (ou a que preferir).
