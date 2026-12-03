# 🎓 Roteiro de Apresentação Final (Parte 3) — UFG Pay no GCP

**Projeto:** UFG Pay - Sistema Distribuído de Pagamentos Acadêmicos  
**Etapa:** Parte 3 — Maturidade Arquitetural, Containerização, Serviços 100% Gerenciados (GCP) e Tolerância a Falhas  

---

## 📊 Sugestão Rápida de Slides (4 Slides Objetivos antes da Demo)

1. **Slide 1 — Evolução até a Maturidade Cloud-Native:**
   - Saída total de VMs clássicas (Compute Engine = **0 instâncias**) para **100% Serviços Gerenciados Serverless no GCP**.
   - Todos os 5 componentes empacotados em `Dockerfile`s multi-stage otimizados no **Google Artifact Registry**.
2. **Slide 2 — Arquitetura no GCP (`Cloud Run 0..1` + `Cloud SQL` + `Memorystore Redis`):**
   - **Frontend + API Gateway + 3 Microsserviços gRPC (`h2c`)** rodando no **Google Cloud Run** com **HTTPS automático** (`*.run.app`) e **escala `0` a `1`** (desliga ocioso e liga sob demanda).
   - **Database-per-Service** real no **Cloud SQL PostgreSQL 17** (`ufg_user_db`, `ufg_wallet_db`, `ufg_campus_db`) + **Memorystore Redis** via *Direct VPC Egress* privado.
3. **Slide 3 — Melhorias Arquiteturais Implementadas (Feedback da Etapa Anterior):**
   - **Preço Oficial no Domínio:** O checkout não confia mais em valor vindo do cliente; o `CampusService` busca o preço oficial no `ufg_campus_db`.
   - **Comunicação gRPC Inter-Microsserviços:** O `CampusService` chama diretamente o `WalletService` via gRPC (`DebitBalance` e `RefundBalance` com registro contábil `ESTORNO`).
   - **Segurança:** Senhas com hash irreversível **BCrypt (`workFactor: 11`)** + segredos no **Secret Manager** + **HTTPS/TLS** ponta a ponta.
4. **Slide 4 — Estratégia de Resiliência e Tolerância a Falhas:**
   - **Retries Automáticos gRPC** (3 tentativas com *Exponential Backoff* `0.4s -> 0.8s -> 1.6s`) + `EnableRetryOnFailure` no Cloud SQL.
   - **Degradação Graciosa:** Catálogo do RU continua disponível via Cache Redis mesmo com queda total do `CampusService`.
   - **Saga de Compensação:** Falha pós-débito aciona estorno automático via gRPC e exibe tudo na **nova Tela de Extrato (`/extrato`)**.

---

## 🖥️ Passo 1: Comprovação no Console do Google Cloud (2 minutos)

Deixe estas abas do Console GCP abertas (Projeto **`ufgpay-prod-56698`**):

1. **Ausência Total de VMs Clássicas (Compute Engine = 0 VMs):**  
   https://console.cloud.google.com/compute/instances?project=ufgpay-prod-56698
2. **Serviços Gerenciados no Cloud Run (HTTPS + Escala `0..1` + Variáveis de Ambiente):**  
   https://console.cloud.google.com/run?project=ufgpay-prod-56698  
   *(Clique em `ufgpay-prod-gateway` $\rightarrow$ aba **Variáveis e Segredos** para mostrar as variáveis configuradas direto no painel do GCP!)*
3. **5 Imagens Publicadas no Google Artifact Registry:**  
   https://console.cloud.google.com/artifacts/docker/ufgpay-prod-56698/southamerica-east1/ufgpay-prod-docker-repo?project=ufgpay-prod-56698
4. **Banco de Dados Gerenciado Cloud SQL Studio (Persistência Real sem Mocks):**  
   https://console.cloud.google.com/sql/instances/ufgpay-prod-postgres17/studio?project=ufgpay-prod-56698
5. **Cache Gerenciado Memorystore for Redis:**  
   https://console.cloud.google.com/memorystore/redis/instances?project=ufgpay-prod-56698

---

## 🌐 Passo 2: Demonstração Funcional via Web / HTTPS + Tela de Extrato (3 minutos)

1. Acesse a URL **`https://ufgpay-prod-frontend-xxxx.southamerica-east1.run.app`** (mostre o cadeado **HTTPS** gerenciado automaticamente pelo Cloud Run).
2. **Cadastro (`201 Created`) & Login JWT (`200 OK`):**
   - Cadastre um aluno institucional (`@ufg.br`).
3. **Recarga PIX (`200 OK`):**
   - Vá em **Recarga Pix** e adicione **R\$ 20,00**.
4. **Compra Segura no RU (`201 Created`):**
   - Vá em **Serviços do Campus**, compre **Refeição RU (R\$ 4,00)** e mostre o **Voucher Digital** emitido (o preço de R\$ 4,00 veio direto do `ufg_campus_db`!).
5. **Nova Tela de Extrato (`/extrato`):**
   - Clique em **Extrato** na barra superior e mostre o histórico real com filtros de **Entradas PIX (+ R\$ 20,00)** e **Gastos no Campus (- R\$ 4,00)**, totalizando **R\$ 16,00**.

---

## 🧪 Passo 3: Demonstração ao Vivo de Tolerância a Falhas (Botão Chaos Mode — 3 minutos)

Clique no botão flutuante **"Simular Resiliência"** no canto inferior esquerdo da tela:

### Cenário A — Queda Total de Microsserviço (`1. Derrubar CampusService`)
1. Ative o botão **1. Derrubar CampusService (gRPC)**.
2. Navegue até **Serviços do Campus**:
   - **Comprovação de Degradação Graciosa:** O cardápio do RU **continua abrindo normalmente**, servido pelo *Fallback* no **Cache Redis**!
3. Clique em **Comprar Voucher**:
   - **Comprovação de Retries + Tratamento de Queda:** O Gateway realiza automaticamente **3 tentativas de reconexão (Retries com Exponential Backoff)** (visíveis nos logs do Cloud Run) e exibe o alerta tratado **`503 Tolerância a Falhas Ativada`**, sem quebrar a aplicação e sem descontar saldo!
4. Desative o botão 1.

### Cenário B — Falha Pós-Débito e Saga de Estorno Inter-Serviços (`2. Falha Pós-Débito`)
1. Ative o botão **2. Falha Pós-Débito (Saga Estorno)**.
2. Em **Serviços do Campus**, clique em **Comprar Voucher (Refeição RU - R\$ 4,00)**:
   - O `CampusService` debita R\$ 4,00 no `WalletService` via gRPC, sofre a pane simulada ao gerar o voucher e **dispara imediatamente `RefundBalance` via gRPC**!
   - A tela exibe o alerta **`503 Saga de Estorno Executada`** informando que os **R\$ 4,00 foram estornados automaticamente** e o saldo permanece **R\$ 16,00**!
3. Abra a **Tela de Extrato (`/extrato`)** e clique em **Atualizar Extrato**:
   - Mostre ao vivo no extrato as duas linhas contábeis gravadas: **`Consumo Campus (- R$ 4,00)`** seguida imediatamente por **`Estorno Saga (+ R$ 4,00)`**!
4. Clique em **Restaurar Todos os Serviços**.

---

## 🗄️ Passo 4: Comprovação SQL Direto no Cloud SQL Studio (2 minutos)

Para recuperar a senha gerada pelo Terraform no Cloud Shell (caso queira autenticar no **Cloud SQL Studio** com o usuário `ufgpay_app`):
```bash
gcloud secrets versions access latest --secret="ufgpay-prod-db-password" --project="ufgpay-prod-56698"
```

Consultas rápidas para colar no **Cloud SQL Studio**:

1. **Base `ufg_user_db` (Mostrando o Hash BCrypt da senha — nunca texto puro!):**
   ```sql
   SELECT matricula, nome, email, senha_hash, criado_em FROM usuarios ORDER BY criado_em DESC;
   ```
2. **Base `ufg_wallet_db` (Mostrando Saldo, PIX, Débitos e o `ESTORNO` real da Saga!):**
   ```sql
   SELECT user_id, saldo_centavos, atualizado_em FROM contas;
   SELECT tipo, valor_centavos, descricao, criado_em FROM transacoes ORDER BY criado_em DESC;
   ```
3. **Base `ufg_campus_db` (Mostrando Vouchers emitidos):**
   ```sql
   SELECT user_id, valor_centavos, status, codigo_voucher, criado_em FROM pedidos_consumo ORDER BY criado_em DESC;
   ```
