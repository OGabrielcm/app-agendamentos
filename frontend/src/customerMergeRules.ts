import type {
  Customer,
  CustomerMergeConfirmationRequest,
  CustomerMergePreviewRequest,
  CustomerMergeSelections,
  CustomerReview,
} from "./customerMergeApi";

export type CustomerMergeSource = "First" | "Second";
export type CustomerMergeField = keyof CustomerMergeSelections;

export const customerMergeFields: CustomerMergeField[] = [
  "name",
  "email",
  "mobile",
  "active",
];

export function emptyCustomerMergeSelections(): CustomerMergeSelections {
  return { name: "", email: "", mobile: "", active: "" };
}

export function customerFieldValue(
  customer: Customer,
  field: CustomerMergeField,
) {
  return field === "active"
    ? customer.active
      ? "Ativo"
      : "Inativo"
    : customer[field];
}

function selectedCustomerId(
  review: CustomerReview,
  selected: CustomerMergeSource | "",
) {
  if (selected === "First") return review.firstCustomer.id;
  if (selected === "Second") return review.secondCustomer.id;
  return "";
}

export function buildCustomerMergePreviewRequest(
  review: CustomerReview,
  survivorCustomerId: string,
  selections: CustomerMergeSelections,
): CustomerMergePreviewRequest {
  return {
    reviewFingerprint: review.reviewFingerprint,
    survivorCustomerId,
    fields: {
      nameSourceCustomerId: selectedCustomerId(review, selections.name),
      emailSourceCustomerId: selectedCustomerId(review, selections.email),
      mobileSourceCustomerId: selectedCustomerId(review, selections.mobile),
      activeSourceCustomerId: selectedCustomerId(review, selections.active),
    },
  };
}

export function customerMergeMatchesDecision(
  detail: CustomerReview,
  request: CustomerMergeConfirmationRequest | null,
) {
  return (
    !!request &&
    detail.survivorCustomerId === request.survivorCustomerId &&
    detail.nameSourceCustomerId === request.fields.nameSourceCustomerId &&
    detail.emailSourceCustomerId === request.fields.emailSourceCustomerId &&
    detail.mobileSourceCustomerId === request.fields.mobileSourceCustomerId &&
    detail.activeSourceCustomerId === request.fields.activeSourceCustomerId
  );
}

export function customerSourceValue(
  detail: CustomerReview,
  customerId: string | null,
  field: CustomerMergeField,
) {
  const customer = [detail.firstCustomer, detail.secondCustomer].find(
    (candidate) => candidate.id === customerId,
  );
  return customer ? customerFieldValue(customer, field) : "Indisponível";
}
