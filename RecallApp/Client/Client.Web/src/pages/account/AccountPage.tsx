import { Center, Loader } from "@mantine/core";

import { toErrorView } from "@/shared/api/errors/errorView";
import { ErrorState } from "@/shared/ui/ErrorState";
import { useMyAccount } from "@/features/account/api/useMyAccount";
import { ProfileCard } from "@/features/account/ui/ProfileCard";
import { RequireSession } from "@/features/session/ui/RequireSession";

/** Страница аккаунта: доступна только с сессией, показывает профиль из домена. */
export function AccountPage() {
  return (
    <RequireSession>
      <AccountContent />
    </RequireSession>
  );
}

function AccountContent() {
  const { data: profile, isPending, isError, error, refetch } = useMyAccount();

  if (isPending) {
    return (
      <Center h="50vh">
        <Loader />
      </Center>
    );
  }

  if (isError) {
    return (
      <ErrorState
        title="Не удалось загрузить профиль"
        view={toErrorView(error)}
        onRetry={refetch}
      />
    );
  }

  return <ProfileCard profile={profile} />;
}
