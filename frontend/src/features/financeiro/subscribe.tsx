export const subscribeEmail = "contato@atendaly.com";

const subject = "Quero assinar o plano pago do Atendaly";
const body =
  "Olá! Quero assinar o plano pago de R$ 50,00 por mês. Meu e-mail de acesso é: ";

export function SubscribeOffer() {
  return (
    <div className="subscribe-offer">
      <a
        className="button primary"
        href={`mailto:${subscribeEmail}?subject=${encodeURIComponent(subject)}&body=${encodeURIComponent(body)}`}
      >
        Quero assinar
      </a>
      <p>
        Escreva para <strong>{subscribeEmail}</strong>. Depois do pagamento, o
        plano é liberado em até 1 dia útil.
      </p>
    </div>
  );
}
