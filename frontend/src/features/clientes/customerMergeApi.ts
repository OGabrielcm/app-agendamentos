import type { Api } from "../../shared/api";
import { json } from "../../shared/api";

export type Customer = {
  id: string;
  name: string;
  email: string;
  mobile: string;
  active: boolean;
};

export type CustomerReviewStatus = "Pending" | "Different" | "Merged";

export type CustomerReviewDecision = {
  survivorCustomerId: string | null;
  nameSourceCustomerId: string | null;
  emailSourceCustomerId: string | null;
  mobileSourceCustomerId: string | null;
  activeSourceCustomerId: string | null;
};

export type CustomerReview = CustomerReviewDecision & {
  id: string;
  status: CustomerReviewStatus;
  createdAtUtc: string;
  decidedAtUtc: string | null;
  emailMatches: boolean;
  mobileMatches: boolean;
  firstCustomer: Customer;
  secondCustomer: Customer;
  reviewFingerprint: string;
};

export type CustomerReviewPage = {
  items: CustomerReview[];
  nextCursor: string | null;
};

export type CustomerMergeSelections = {
  name: "First" | "Second" | "";
  email: "First" | "Second" | "";
  mobile: "First" | "Second" | "";
  active: "First" | "Second" | "";
};

export type CustomerMergePreviewRequest = {
  reviewFingerprint: string;
  survivorCustomerId: string;
  fields: {
    nameSourceCustomerId: string;
    emailSourceCustomerId: string;
    mobileSourceCustomerId: string;
    activeSourceCustomerId: string;
  };
};

export type CustomerMergeConfirmationRequest = CustomerMergePreviewRequest & {
  previewDigest: string;
};

export type CustomerMergePreview = {
  contractVersion: string;
  reviewId: string;
  reviewFingerprint: string;
  survivorCustomerId: string;
  sourceCustomerId: string;
  result: Customer;
  differingFields: string[];
  associations: {
    customerId: string;
    bookings: number;
    proposals: number;
    links: number;
    notifications: number;
    failedNotifications: number;
    inboxEntries: number;
    reviews: number;
  }[];
  conflicts: { code: string; count: number; message: string }[];
  previewDigest: string;
};

export type CustomerMergeRecovery = {
  review: CustomerReview;
  selections: CustomerMergeSelections;
  preview: CustomerMergePreview | null;
  request: CustomerMergeConfirmationRequest | null;
};

const pendingByApi = new WeakMap<Api, Map<string, CustomerMergeRecovery>>();

function reviewPath(basePath: string, reviewId: string) {
  return `${basePath}/revisoes/${encodeURIComponent(reviewId)}`;
}

export function listCustomerReviews(
  api: Api,
  basePath: string,
  status: CustomerReviewStatus,
  cursor: string | null,
  signal: AbortSignal,
) {
  const query = new URLSearchParams({ status });
  if (cursor) query.set("cursor", cursor);
  return api<CustomerReviewPage>(`${basePath}/revisoes?${query}`, { signal });
}

export function getCustomerReviewDetail(
  api: Api,
  basePath: string,
  reviewId: string,
  signal: AbortSignal,
) {
  return api<CustomerReview>(reviewPath(basePath, reviewId), { signal });
}

export function previewCustomerMerge(
  api: Api,
  basePath: string,
  reviewId: string,
  request: CustomerMergePreviewRequest,
  signal: AbortSignal,
) {
  return api<CustomerMergePreview>(
    `${reviewPath(basePath, reviewId)}/previa-unificacao`,
    {
      ...json("POST", request),
      signal,
    },
  );
}

export function confirmCustomerMerge(
  api: Api,
  basePath: string,
  reviewId: string,
  request: CustomerMergeConfirmationRequest,
  signal: AbortSignal,
) {
  return api<CustomerReview>(
    `${reviewPath(basePath, reviewId)}/confirmar-unificacao`,
    {
      ...json("POST", request),
      signal,
    },
  );
}

function recoveryKey(basePath: string, reviewId: string) {
  return `${basePath}\u0000${reviewId}`;
}

export function rememberCustomerMergeRecovery(
  api: Api,
  basePath: string,
  recovery: CustomerMergeRecovery,
) {
  const entries =
    pendingByApi.get(api) ?? new Map<string, CustomerMergeRecovery>();
  entries.set(recoveryKey(basePath, recovery.review.id), recovery);
  pendingByApi.set(api, entries);
}

export function pendingCustomerMergeRecovery(api: Api, basePath: string) {
  const prefix = `${basePath}\u0000`;
  return (
    [...(pendingByApi.get(api)?.entries() ?? [])].find(([key]) =>
      key.startsWith(prefix),
    )?.[1] ?? null
  );
}

export function clearCustomerMergeRecovery(
  api: Api,
  basePath: string,
  reviewId: string,
) {
  const entries = pendingByApi.get(api);
  entries?.delete(recoveryKey(basePath, reviewId));
  if (entries?.size === 0) pendingByApi.delete(api);
}
