Fonte histórica: [a92f7ff / docs/assistente-ia.md](https://github.com/OGabrielcm/app-agendamentos/blob/a92f7ff1618556812cf22674112a1a4298c3a6f1/docs/assistente-ia.md). Texto/evidências pertencem ao contexto de origem; produto e procedimentos atuais estão no [índice](../../README.md). Os endereços locais foram reconciliados sem renovar o aceite da origem.

# Assistente de agendamento com IA local

**Documento histórico.** O assistente abaixo dependia do catálogo e da agenda do protótipo v1. Gabriel autorizou sua retirada em 28/09/2026; os comandos, rotas e o avaliador descritos aqui não pertencem mais ao código ativo. A função de IA que ajudará o usuário da v2 será definida separadamente. Não executar este roteiro como procedimento atual.

E1 da evolução. Backend interpreta pedidos com Ollama/qwen3:4b e resolve cadastros na aplicação. IA remota foi adiada por Gabriel; não há chave de provedor, chamada paga ou fallback cloud nesta versão.

## Iniciar para testes

No Mac, instalar Ollama, iniciar o serviço restrito à máquina e baixar o modelo:

```sh
brew install ollama
OLLAMA_HOST=127.0.0.1:11434 OLLAMA_NO_CLOUD=1 OLLAMA_NUM_PARALLEL=1 ollama serve
```

Em outro terminal:

```sh
ollama pull qwen3:4b
dotnet build Agendamentos.slnx -c Release
python3 scripts/start-ui-qa.py --session evolution --with-local-ai
```

Usar as URLs efetivamente retornadas e as contas privadas do manifesto. Não copiar o manifesto nem senhas para o Git. Esse ambiente cria banco isolado e preserva dados anteriores. Após reconstruir a API, reiniciá-la com `python3 scripts/restart-ui-qa.py work/ui-qa-evolution/environment.json --with-local-ai`.

Na aplicação, entrar como atendente → Novo agendamento → Agendar com ajuda da IA. Digitar um pedido, buscar sugestões, preencher o formulário, revisar os campos, escolher o horário e confirmar. Não existe criação automática pelo assistente. Campos ausentes/ambíguos precisam ser escolhidos no formulário.

A configuração padrão é `Assistant:Enabled=false`. Quando desabilitado, o fluxo manual permanece disponível e a ação de IA não é apresentada. A publicação não depende de acesso ao Mac do responsável.

## Contrato

- GET /api/assistente/status: configuração de disponibilidade e modo, somente Atendente.
- POST /api/assistente/interpretar: pedido de 3–800 caracteres; retorna rascunho, esclarecimentos, cadastros candidatos e até três horários consultados. Não grava reservas.
- Saída do modelo: intenção, nome do cliente/serviço/profissional, data, período e hora solicitada. IDs são resolvidos localmente; o modelo não recebe a lista de clientes ou telefones.
- Datas relativas usam relógio e fuso da unidade. Datas passadas e consultas além de um ano geram esclarecimento. A seleção final continua submetida à validação do fluxo de reservas existente.
- Uma inferência por vez, até seis solicitações por minuto por conta e 100 tentativas/dia por instância local. O contador diário é de proteção de recursos, reside em memória e reinicia com a API. Não é um sistema de faturamento.
- Timeout padrão 90 segundos; erro de transporte, saída truncada ou esquema inválido retorna mensagem recuperável. O modelo não recebe ferramentas de execução.
- Endpoint aceita somente HTTP em 127.0.0.1 e não segue redirecionamentos. Modelo permitido nesta versão: qwen3:4b local. Nenhuma origem fornecida pelo pedido é acessada.
- Logs registram duração, modelo, sucesso/falha e contagem de tokens, sem texto do pedido, senhas ou catálogo.

## Avaliação real

```sh
dotnet run --project backend/Agendamentos.AiEvaluation -c Release -- work/ai/evaluation.json
```

O avaliador contém 20 pedidos com data de referência controlada. Ele chama o mesmo adaptador real do backend; não substitui a avaliação de UI/persistência. Saída JSON preserva cada resultado e tempo. Meta: pelo menos 18/20 e todos os cinco casos de intenção não suportada aprovados. Os testes determinísticos em xUnit cobrem transporte, schema, permissões e banco sem depender de download de modelo no CI.

No Mac de 8 GB usado nesta rodada, evitar compilar a solução ao mesmo tempo que o modelo gera respostas. É possível descarregar o modelo com `ollama stop qwen3:4b`; o próximo pedido o carrega novamente. A primeira consulta inclui o tempo de carga.

Avaliação real: primeira passagem 11/20; segunda 18/20, ainda com duas intenções fora de escopo incorretas; terceira 19/20 e os cinco casos críticos recusados corretamente. O caso genérico "Quero agendar" teve a palavra agendar extraída como serviço e permanece registrado como erro do modelo; como não corresponde ao cadastro, a aplicação pede esclarecimento. As falhas anteriores foram preservadas no estado de QA.

## Referências

- [Ollama generate](https://docs.ollama.com/api/generate)
- [Saída estruturada](https://docs.ollama.com/capabilities/structured-outputs)
- [Modelo local](https://ollama.com/library/qwen3:4b)
