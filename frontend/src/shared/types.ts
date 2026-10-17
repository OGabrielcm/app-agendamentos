export type User = {
  id: string;
  nome: string;
  gerenciaContas?: boolean;
};
export type Session = { accessToken: string; expiresAt: string; usuario: User };
