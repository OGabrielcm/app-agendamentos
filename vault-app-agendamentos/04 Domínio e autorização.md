---
tags: [agenda, dominio, seguranca]
atualizado_em: 2026-09-29
---
# Domínio e autorização

`Usuario` identifica a pessoa. Sua atuação particular usa `PersonalOwnerId`. Uma empresa usa `EmpresaId`, possui `ProprietarioId`, espaços e vínculos. O vínculo define papel empresarial, estado e funções delegadas. A API lê esses dados **no servidor em toda operação**; esconder botões não substitui autorização.

O proprietário vê sua empresa e pode administrar vínculos e espaços. O profissional vinculado organiza prioritariamente os próprios atendimentos; acesso aos dados de colegas exige função correspondente. `CanManageUsers` é uma permissão global para **contas do sistema**, não concede propriedade ou função empresarial. Tokens antigos com papel global não definem acesso v2.

Empresa pode operar com assinatura ativa ou, no piloto interno, `PilotoAtivo`. Os dois estados são distintos. Somente a CLI administrativa altera o piloto e grava motivo na auditoria; o dono não recebe um botão de autoativação. Desativar preserva histórico e bloqueia novas escritas operacionais, mantendo consulta e cancelamento autorizados.

Convite profissional contém espaço e períodos semanais. Pendente reserva espaço; aceite revalida conflitos e ativa vínculo. Links de atendimento do cliente usam segredo individual: somente hash no banco, um novo link revoga o anterior. Não colocar links ou tokens nas notas.

**Publicado no recorte `a705e08`:** propriedade não concede atuação profissional automaticamente. O dono propõe seus períodos em rota própria, que fixa identidade e papel no servidor, e precisa aceitá-los. O aceite reaplica as regras de conflito com agenda particular e outras empresas. `EspacosGerir` autoriza renomear/ativar/desativar espaços, mas a desativação é recusada se houver atendimento futuro, convite vigente ou período aceito ativo; a capacidade vale também na reativação. A UI recebe `podeGerirCatalogo`, enquanto a API mantém a verificação efetiva. Ver [ADR-40](https://github.com/emmanuelulb/app-agendamentos/blob/main/ADR.md) e [SDD de gestão](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-gestao-empresa.md).

**Publicado em `681e9e5`:** proprietário pode criar identidade ainda pendente para alguém sem conta, sem conceder gestão global. Link empresarial só vale para aquele convite e uma conta ainda não ativada; conta já existente não recebe link de senha desse fluxo. Ver o acordo antes da senha não substitui o aceite explícito após login. Expiração/revogação impedem consumo, e renovação revalida espaço/horário. Não colocar segredos de convite nestas notas.

**Limite do piloto:** link entregue manualmente comprova posse do segredo, não titularidade do e-mail. `EmailConfirmed` permanece falso; compartilhar com o destinatário certo é responsabilidade da operação. Verificação real do endereço ainda depende da comunicação futura.

**Proposta de horário publicada:** dono particular ou operador empresarial autorizado propõe; o cliente decide apenas com o link individual válido para seu atendimento. O servidor revalida contexto, vínculo, operação habilitada, cota e conflitos no aceite. Revogar exige permissão de operar o atendimento. A rota antiga de remarcação direta responde 409 sem escrita; clientes da API precisam migrar para proposta e aceite. [Contrato](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-propostas-atendimento.md).

**Transferência publicada em `7fad2e3`:** só proprietário/`AgendaGerir` troca profissional ou espaço; quem opera o próprio atendimento sem essa função continua limitado a horário. O alvo deve ter vínculo/período aceito na mesma empresa. Trocar profissional exige serviço ativo do catálogo centralizado; no modo por profissional, a interface mantém a pessoa e pode mudar horário/espaço compatível. O link individual é a única autorização do cliente para aceitar. [SDD](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-transferencia-atendimento.md).

**Alteração de horários integrada, não publicada:** só o proprietário propõe nova escala a um vínculo profissional ativo; o profissional convidado aceita/recusa, e só o dono revoga. A consulta dos atendimentos futuros afetados é limitada ao dono e ao profissional enquanto seu vínculo/acordo anterior estiver ativo; após saída, o antigo profissional recebe 404. Não são expostos clientes de outros contextos. O acordo antigo protege a agenda até o aceite; reservas incompatíveis exigem resolução explícita com o cliente antes da vigência. Termos financeiros são um recorte separado. Estas rotas ainda não estão na API pública. [SDD](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-alteracao-acordo-horarios.md).

**Saída em branch, não publicada:** apenas profissional vinculado pede sua própria data e apenas o proprietário decide; ambos consultam impacto dentro daquela empresa. A aprovação não extingue acesso nem apaga reservas, mas o servidor rejeita novos atendimentos destinados ao profissional a partir da data aprovada. Com data atingida e impacto vazio, o worker encerra vínculo, retira permissões efetivas pelo estado e mantém atuação particular. Pedido pendente por sete dias não vira saída automática. [Contrato](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-saida-vinculo.md).

Fontes: [regras aprovadas](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/regras-negocio-v2.md), [API](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/api.md), [piloto](https://github.com/emmanuelulb/app-agendamentos/blob/main/docs/sdd-v2-piloto-empresarial.md) e [[07 Decisões]].
