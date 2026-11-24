import { Brand, Icon } from "../../shared/components/UI";

const benefits = [
  {
    title: "Agenda do seu jeito",
    text: "Dia, semana e mês, com expediente, bloqueios e confirmação de chegada.",
  },
  {
    title: "Clientes e serviços",
    text: "Cadastro rápido, histórico de atendimentos e preço guardado em cada marcação.",
  },
  {
    title: "Financeiro claro",
    text: "Recebimentos, despesas e o resultado do mês em um só lugar.",
  },
  {
    title: "WhatsApp à mão",
    text: "Mensagem pronta para confirmar ou remarcar, enviada por você.",
  },
];

const steps = [
  {
    title: "Cadastre serviços e horários",
    text: "Diga o que você faz, quanto cobra e em quais dias e horários atende.",
  },
  {
    title: "Agende e confirme",
    text: "Marque o atendimento em segundos, confirme pelo WhatsApp e registre a chegada.",
  },
  {
    title: "Receba e acompanhe",
    text: "Registre o pagamento em Pix, cartão ou dinheiro e veja quanto sobrou no mês.",
  },
];

const financePoints = [
  "Recebimentos por Pix, crédito, débito ou dinheiro, com desconto quando houver.",
  "Quem ainda não pagou fica na lista “A receber”, pronta para cobrar pelo WhatsApp.",
  "Despesas do mês e o quanto sobrou, sem planilha.",
  "Sua chave Pix fica salva no app.",
];

const comparison: [string, string, string][] = [
  ["Agendamentos por mês", "Até 30", "Sem limite"],
  ["Agenda, clientes e serviços", "Sim", "Sim"],
  ["Mensagens prontas de WhatsApp", "Sim", "Sim"],
  ["Financeiro completo", "Nos primeiros 30 dias", "Sempre"],
  ["Exportação dos seus dados", "Sempre", "Sempre"],
];

const faq = [
  {
    q: "Preciso instalar algum aplicativo?",
    a: "Não. O Atendaly funciona no navegador do celular e do computador. É só entrar em atendaly.com.",
  },
  {
    q: "Preciso de cartão de crédito para começar?",
    a: "Não. O plano Grátis não pede nenhum dado de pagamento.",
  },
  {
    q: "O que o plano Grátis inclui?",
    a: "Até 30 agendamentos por mês, agenda, clientes, serviços e mensagens de WhatsApp. O Financeiro fica completo nos primeiros 30 dias da conta.",
  },
  {
    q: "O que acontece depois dos 30 dias?",
    a: "A agenda continua funcionando no plano Grátis. O Financeiro passa a fazer parte do plano Profissional, e seus dados continuam guardados.",
  },
  {
    q: "Como assino o plano Profissional?",
    a: "Por enquanto, escreva para contato@atendaly.com. Depois do pagamento, o plano é liberado em até 1 dia útil.",
  },
  {
    q: "As mensagens de WhatsApp saem sozinhas?",
    a: "Não. O Atendaly prepara o texto e você envia pelo seu próprio WhatsApp, do jeito que já conversa com seus clientes.",
  },
  {
    q: "Posso cancelar quando quiser?",
    a: "Sim. O plano é mensal e não renova sozinho. Nos primeiros 7 dias depois da liberação, você pode desistir com devolução integral.",
  },
  {
    q: "Meus dados são meus?",
    a: "Sim. Você exporta seus dados quando quiser, inclusive no plano Grátis. O tratamento segue a LGPD e está descrito no aviso de privacidade.",
  },
];

const companyTiers = [
  { spaces: 5, label: "Até 5 espaços" },
  { spaces: 10, label: "Até 10 espaços" },
  { spaces: 20, label: "Até 20 espaços" },
];

function scrollTo(id: string) {
  document.getElementById(id)?.scrollIntoView({ behavior: "smooth" });
}

function Phone({ src, alt }: { src: string; alt: string }) {
  return (
    <figure className="landing-phone">
      <img src={src} alt={alt} width={390} height={844} loading="lazy" />
    </figure>
  );
}

export default function LandingPage() {
  return (
    <main className="landing-page">
      <header className="landing-header">
        <Brand />
        <a className="button secondary" href="#/login">
          Entrar
        </a>
      </header>

      <section className="landing-hero" aria-labelledby="landing-title">
        <div className="landing-hero-text">
          <span className="eyebrow">PARA PROFISSIONAIS AUTÔNOMOS</span>
          <h1 id="landing-title">
            Sua agenda, seus clientes e seu financeiro no mesmo lugar.
          </h1>
          <p>
            Organize os atendimentos pelo celular, sem planilha e sem papel.
            Comece grátis e assine quando precisar de mais.
          </p>
          <div className="landing-actions">
            <a className="button primary" href="#/cadastro">
              Começar grátis
              <Icon name="arrow" size={17} />
            </a>
            <button
              type="button"
              className="button secondary"
              onClick={() => scrollTo("landing-como-funciona")}
            >
              Ver como funciona
            </button>
          </div>
          <p className="landing-note">
            Sem cartão de crédito. Funciona no navegador do celular.
          </p>
        </div>
        <Phone
          src="/landing/agenda.webp"
          alt="Tela da agenda do Atendaly com os atendimentos do dia, o previsto e o próximo cliente"
        />
      </section>

      <section className="landing-benefits" aria-label="O que você encontra">
        {benefits.map((item) => (
          <article key={item.title} className="landing-card">
            <Icon name="check" size={18} />
            <h2>{item.title}</h2>
            <p>{item.text}</p>
          </article>
        ))}
      </section>

      <section
        id="landing-como-funciona"
        className="landing-steps"
        aria-labelledby="landing-steps-title"
      >
        <span className="eyebrow">COMO FUNCIONA</span>
        <h2 id="landing-steps-title" className="landing-section-title">
          Do primeiro horário ao fechamento do mês
        </h2>
        <ol className="landing-step-list">
          {steps.map((step, index) => (
            <li key={step.title} className="landing-card">
              <span className="landing-step-number" aria-hidden="true">
                {index + 1}
              </span>
              <h3>{step.title}</h3>
              <p>{step.text}</p>
            </li>
          ))}
        </ol>
      </section>

      <section
        className="landing-feature"
        aria-labelledby="landing-finance-title"
      >
        <div className="landing-feature-text">
          <span className="eyebrow">FINANCEIRO</span>
          <h2 id="landing-finance-title" className="landing-section-title">
            Pix, cartão ou dinheiro: você sabe quanto entrou e quanto sobrou
          </h2>
          <ul className="landing-checklist">
            {financePoints.map((point) => (
              <li key={point}>
                <Icon name="check" size={16} />
                <span>{point}</span>
              </li>
            ))}
          </ul>
        </div>
        <Phone
          src="/landing/financeiro.webp"
          alt="Tela do financeiro do Atendaly com o balanço do mês, recebidos, despesas e valores a receber"
        />
      </section>

      <section
        id="landing-planos"
        className="landing-plans"
        aria-labelledby="landing-plans-title"
      >
        <span className="eyebrow">PLANOS</span>
        <h2 id="landing-plans-title">Para quem atende por conta própria</h2>
        <div className="landing-plan-grid">
          <article className="landing-plan" aria-labelledby="plan-free">
            <h3 id="plan-free">Grátis</h3>
            <p className="landing-price">
              <strong>R$ 0</strong>
              <span>por mês</span>
            </p>
            <p className="landing-plan-note">Sem cartão de crédito.</p>
            <a className="button secondary" href="#/cadastro">
              Começar grátis
            </a>
          </article>
          <article
            className="landing-plan featured"
            aria-labelledby="plan-paid"
          >
            <h3 id="plan-paid">Profissional</h3>
            <p className="landing-price">
              <strong>R$ 50,00</strong>
              <span>por mês</span>
            </p>
            <p className="landing-plan-note">
              Comece no Grátis e assine quando precisar.
            </p>
            <a className="button primary" href="#/cadastro">
              Criar conta
            </a>
          </article>
        </div>

        <div className="landing-table-wrap">
          <table className="landing-compare">
            <caption>O que cada plano inclui</caption>
            <thead>
              <tr>
                <th scope="col">Recurso</th>
                <th scope="col">Grátis</th>
                <th scope="col">Profissional</th>
              </tr>
            </thead>
            <tbody>
              {comparison.map(([feature, free, paid]) => (
                <tr key={feature}>
                  <th scope="row">{feature}</th>
                  <td>{free}</td>
                  <td>{paid}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        <h2 className="landing-subtitle">Para empresas</h2>
        <div className="landing-plan-grid compact">
          {companyTiers.map((tier) => (
            <article
              key={tier.spaces}
              className="landing-plan soon"
              aria-label={`${tier.label}, em breve`}
            >
              <h3>{tier.label}</h3>
              <span className="landing-soon">Em breve</span>
            </article>
          ))}
        </div>
      </section>

      <section
        id="landing-faq"
        className="landing-faq"
        aria-labelledby="landing-faq-title"
      >
        <span className="eyebrow">PERGUNTAS FREQUENTES</span>
        <h2 id="landing-faq-title" className="landing-section-title">
          Antes de começar
        </h2>
        <div className="landing-faq-list">
          {faq.map((item) => (
            <details key={item.q}>
              <summary>{item.q}</summary>
              <p>{item.a}</p>
            </details>
          ))}
        </div>
        <div className="landing-final">
          <h2 className="landing-section-title">
            Organize sua agenda ainda hoje
          </h2>
          <a className="button primary" href="#/cadastro">
            Começar grátis
            <Icon name="arrow" size={17} />
          </a>
        </div>
      </section>

      <footer className="landing-footer">
        <div className="landing-footer-brand">
          <Brand />
          <p>
            Agenda, clientes e financeiro para quem atende por conta própria.
          </p>
          <a className="landing-footer-mail" href="mailto:contato@atendaly.com">
            <Icon name="mail" size={16} />
            contato@atendaly.com
          </a>
        </div>
        <nav className="landing-footer-nav" aria-label="Rodapé">
          <div>
            <h2>Produto</h2>
            <ul>
              <li>
                <button
                  type="button"
                  onClick={() => scrollTo("landing-como-funciona")}
                >
                  Como funciona
                </button>
              </li>
              <li>
                <button
                  type="button"
                  onClick={() => scrollTo("landing-planos")}
                >
                  Planos
                </button>
              </li>
              <li>
                <button type="button" onClick={() => scrollTo("landing-faq")}>
                  Perguntas frequentes
                </button>
              </li>
            </ul>
          </div>
          <div>
            <h2>Conta</h2>
            <ul>
              <li>
                <a href="#/cadastro">Criar conta grátis</a>
              </li>
              <li>
                <a href="#/login">Entrar</a>
              </li>
              <li>
                <a href="#/esqueci-senha">Esqueci minha senha</a>
              </li>
            </ul>
          </div>
          <div>
            <h2>Legal</h2>
            <ul>
              <li>
                <a href="/legal/privacidade-v1.0.html">Aviso de privacidade</a>
              </li>
              <li>
                <a href="/legal/termos-v1.0.html">Termos de uso</a>
              </li>
            </ul>
          </div>
        </nav>
        <div className="landing-footer-bottom">
          <span>© {new Date().getFullYear()} Atendaly. Feito no Brasil.</span>
          <span>Seus dados são seus: exporte quando quiser.</span>
        </div>
      </footer>
    </main>
  );
}
