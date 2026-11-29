@automatizable @smoke-login
Feature: Inicio de sesión con las cuentas existentes de QA
  Como usuario, quiero iniciar sesión con mi cuenta existente
  para confirmar que puedo acceder al portal correspondiente a mi rol.

  Scenario: El administrador accede a su portal
    When inicio sesión con las credenciales configuradas para "Administrador"
    Then veo la página "Panel de administración"

  Scenario: El cajero accede a su portal
    When inicio sesión con las credenciales configuradas para "Cajero"
    Then veo la página "Panel del cajero"

  Scenario: El lavador accede a su portal
    When inicio sesión con las credenciales configuradas para "Lavador"
    Then veo la página "Mi información"
