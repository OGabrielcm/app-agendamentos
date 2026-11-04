import type { Api } from "../../shared/api";
import type { User } from "../../shared/types";
import PasswordChange from "./PasswordChange";
import PersonalDataExport from "../privacidade/PersonalDataExport";
import PrivacyInventoryPreview from "../privacidade/PrivacyInventoryPreview";
import PersonalAudit from "../privacidade/PersonalAudit";
import ProfessionalAccountPage from "./ProfessionalAccountPage";
import { professionalMode } from "../../shared/mode";
export default function MyAccountPage({
  api,
  user,
  logout,
  renamed = () => {},
}: {
  api: Api;
  user: User;
  logout: () => Promise<void>;
  renamed?: (name: string, profession: string | null) => void;
}) {
  if (professionalMode)
    return (
      <ProfessionalAccountPage
        api={api}
        user={user}
        logout={logout}
        renamed={renamed}
      />
    );
  return (
    <section className="page">
      <header className="page-header">
        <div>
          <h1>Minha conta</h1>
          <p>
            {user.nome} ·{" "}
            {user.gerenciaContas ? "Gestão de contas" : "Conta ativa"}
          </p>
        </div>
      </header>
      <PasswordChange api={api} logout={logout} />
      <PersonalDataExport key={`export-${user.id}`} api={api} />
      <PrivacyInventoryPreview api={api} scope="conta" subjectId={user.id} />
      <PersonalAudit key={`audit-${user.id}`} api={api} />
    </section>
  );
}
