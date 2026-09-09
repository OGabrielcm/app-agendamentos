export type Role = "Atendente" | "Prestador";
export type User = {
  id: string;
  nome: string;
  papel: Role;
  prestadorId: string | null;
  gerenciaContas?: boolean;
};
export type Session = { accessToken: string; expiresAt: string; usuario: User };
export type CatalogKind = "clientes" | "prestadores" | "servicos";
export type Catalog = {
  id: string;
  nome: string;
  ativo: boolean;
  telefone?: string;
  duracaoMinutos?: number;
  preco?: number | null;
  requerPrestador?: boolean;
};
export type Booking = {
  id: string;
  clienteId: string;
  clienteNome: string;
  clienteTelefone: string;
  servicoId: string;
  servicoNome: string;
  prestadorId: string | null;
  prestadorNome: string | null;
  data: string;
  horaInicio: string;
  horaFim: string;
  status: "Agendado" | "Cancelado" | "Concluido";
};
export type Agenda = {
  data: string;
  fusoHorario: string;
  agendamentos: Booking[];
};
export type Slot = { horaInicio: string; horaFim: string };
export type Hours = { fusoHorario: string; horarios: Slot[] };
export const days = [
  "Domingo",
  "Segunda",
  "Terca",
  "Quarta",
  "Quinta",
  "Sexta",
  "Sabado",
] as const;
export const dayNames = [
  "Domingo",
  "Segunda-feira",
  "Terça-feira",
  "Quarta-feira",
  "Quinta-feira",
  "Sexta-feira",
  "Sábado",
];
export type WindowDay = {
  id: string;
  servicoId: string;
  diaSemana: (typeof days)[number];
  horarioAbertura: string;
  horarioFechamento: string;
  ativo: boolean;
};
export type WindowResult = {
  disponibilidade: WindowDay;
  agendamentosCancelados: Booking[];
};
