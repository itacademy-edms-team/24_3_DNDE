import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { RouterProvider } from "react-router";

import { FatalErrorGuard } from "./app/FatalErrorGuard";
import { Providers } from "./app/providers";
import { router } from "./app/router";
import "./styles/app.css";

createRoot(document.getElementById("root")!).render(
  <StrictMode>
    <FatalErrorGuard>
      <Providers>
        <RouterProvider router={router} />
      </Providers>
    </FatalErrorGuard>
  </StrictMode>,
);
