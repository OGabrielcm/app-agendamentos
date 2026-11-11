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

const companyTiers = [
  { spaces: 5, label: "Até 5 espaços" },
  { spaces: 10, label: "Até 10 espaços" },
  { spaces: 20, label: "Até 20 espaços" },
];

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
            Criar conta grátis
            <Icon name="arrow" size={17} />
          </a>
          <button
            type="button"
            className="button secondary"
            onClick={() =>
              document
                .getElementById("landing-planos")
                ?.scrollIntoView({ behavior: "smooth" })
            }
          >
            Ver planos
          </button>
        </div>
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
            <ul>
              <li>Até 30 agendamentos por mês</li>
              <li>Financeiro completo nos primeiros 30 dias</li>
              <li>Exportação dos seus dados a qualquer momento</li>
            </ul>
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
            <ul>
              <li>Agendamentos sem o limite de 30 por mês</li>
              <li>Financeiro completo sempre liberado</li>
              <li>Exportação dos seus dados a qualquer momento</li>
            </ul>
            <a className="button primary" href="#/cadastro">
              Criar conta
            </a>
          </article>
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

      <footer className="landing-footer">
        <span>Atendaly · Gestão de atendimentos</span>
        <a href="#/login">Já tenho conta</a>
        <a href="/legal/privacidade-v1.0.html">Privacidade</a>
        <a href="/legal/termos-v1.0.html">Termos de uso</a>
      </footer>
    </main>
  );
}
