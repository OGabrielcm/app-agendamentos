# Piloto empresarial interno

Base publicada: main 5aefd41 em 28/09/2026. A PR #19 foi integrada e publicada para teste interno. Gabriel autorizou merges autônomos posteriores somente neste repositório, após revisão e verificações.

- Empresa nasce com PilotoAtivo=false. Opera quando AssinaturaAtiva OU PilotoAtivo; assinatura não é simulada e a capacidade existente de cinco espaços permanece.
- Somente CLI administrativa set-company-pilot --company-id <uuid> --enabled true|false --reason <motivo> altera o piloto. Motivo obrigatório, máximo 500 caracteres, sem segredos/dados de clientes. Auditoria registra empresa, horário, motivo e autor nulo (procedimento administrativo). Repetir o mesmo estado não duplica evento. Não há endpoint de ativação nem controle exposto ao proprietário.
- Desativação conserva vínculos, períodos, cadastros e compromissos; bloqueia escritas que exigiam assinatura, mas mantém leitura, cancelamento e registro de resultado. Permissões e proteção de conflitos continuam no servidor.
- DTOs acrescentam o estado de piloto e acesso operacional sem remover os campos de assinatura. Interface mostra Piloto interno; rascunho continua limitado.
- Empresas passa a mostrar convites recebidos, proposta de novos convites para contas já ativas, períodos por espaço, aceite/recusa/revogação e funções da equipe. Aceite mostra o acordo antes da confirmação; erros/conflitos aparecem sem presumir gravação. Funções financeiras futuras não são apresentadas como módulo pronto.
- Convites continuam válidos sete dias e revalidam disponibilidade; DTO inclui nome do espaço para que o convidado compreenda o acordo antes de possuir vínculo. Lista de vínculos inclui nome da pessoa. Empresa informa se a pessoa pode gerir espaços, permitindo que a delegação seja usada pela interface e removendo o controle após revogação.
- Fora deste recorte: autoativação, cobrança, novos planos, cadastro pelo convite, vínculo profissional do próprio dono, alteração/saída de acordos e nova IA.

Aceite: empresa ativada pela CLI, profissional convidado pela UI aceita pela UI, recursos contextuais são cadastrados e atendimento empresarial é criado pela UI sem SQL de preparação de licença. Testar desativação, repetição, isolamento, permissões revogadas, convite vencido e conflito no aceite. Nova migration é somente aditiva.
