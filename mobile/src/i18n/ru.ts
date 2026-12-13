import type { Strings } from './en';

/** Russian UI text. The Strings type makes it list every English key. */
export const ru: Strings = {
  common: {
    cancel: 'Отмена',
    tryAgain: 'Повторить',
    somethingWentWrong: 'Что-то пошло не так.',
    cannotReachServer:
      'Не удаётся подключиться к серверу. Проверьте подключение и адрес сервера в настройках.',
    familyMember: 'Член семьи',
    you: 'Вы',
    avatar: name => `Аватар: ${name}`,
  },
  time: {
    unknown: 'неизвестно',
    justNow: 'только что',
    minutesAgo: n => `${n} мин назад`,
    hoursAgo: n => `${n} ч назад`,
    daysAgo: n => `${n} дн. назад`,
  },
  day: {
    today: 'Сегодня',
    yesterday: 'Вчера',
    previous: 'Предыдущий день',
    next: 'Следующий день',
    choose: (day: string) => `${day}, выбрать дату`,
    previousMonth: 'Предыдущий месяц',
    nextMonth: 'Следующий месяц',
    close: 'Закрыть',
  },
  nav: {
    createAccount: 'Регистрация',
    forgotPassword: 'Восстановление пароля',
    familyMap: 'Карта семьи',
    map: 'Карта',
    places: 'Места',
    settings: 'Настройки',
    newPlace: 'Новое место',
    editPlace: 'Изменить место',
  },
  login: {
    subtitle: 'Войдите, чтобы видеть свою семью на карте.',
    email: 'Эл. почта',
    password: 'Пароль',
    signIn: 'Войти',
    createAccount: 'Создать аккаунт',
    forgotPassword: 'Забыли пароль?',
    invalidCredentials:
      'Неверная почта или пароль, либо аккаунт временно заблокирован.',
  },
  register: {
    hint: 'Не менее 12 символов: строчные и заглавные буквы, цифра и символ.',
    confirmPassword: 'Повторите пароль',
    createAccount: 'Создать аккаунт',
    failed: 'Не удалось зарегистрироваться.',
    passwordNeeds: problems =>
      `Пароль должен содержать: ${problems.join(', ')}.`,
    passwordsDoNotMatch: 'Пароли не совпадают.',
  },
  password: {
    minLength: 'не менее 12 символов',
    lowercase: 'строчную букву',
    uppercase: 'заглавную букву',
    digit: 'цифру',
    symbol: 'символ',
  },
  forgotPassword: {
    intro:
      'Попросите члена семьи нажать на ваше имя на карте FamilyNest и выбрать «Сбросить пароль». Он получит код из 6 цифр и передаст его вам; код действует 1 час.',
    code: 'Код сброса',
    newPassword: 'Новый пароль',
    confirmPassword: 'Повторите новый пароль',
    setPassword: 'Сохранить новый пароль',
    invalidCode: 'Код неверный или устарел. Попросите новый.',
  },
  familySetup: {
    title: 'Настройка семьи',
    newFamily: 'Создать новую семью',
    familyName: 'Название семьи',
    create: 'Создать семью',
    orJoin: 'Или присоединиться по приглашению',
    invitationCode: 'Код приглашения',
    join: 'Присоединиться',
    signOut: 'Выйти',
    invalidInvitation:
      'Приглашение недействительно или истекло. Попросите новое.',
  },
  map: {
    pausedSharing: names => `Передача приостановлена: ${names.join(', ')}`,
    followMe: 'Следить за мной',
    following: 'Слежу за вами',
    followLabel: 'Следить за моим местоположением',
    markerLabel: (name, time, battery) =>
      `${name}, обновлено ${time}, заряд ${battery}%`,
    closeSelection: 'Закрыть',
  },
  member: {
    sharingPaused: 'Передача местоположения приостановлена',
    battery: percent => `Заряд ${percent}%`,
    lastUpdate: time => `Обновлено ${time}`,
    noLocation: 'Местоположение ещё не передавалось',
    latestLocation: 'Последнее местоположение',
    lastOfDay: 'Последнее местоположение за день',
    timeline: 'Хронология',
    noHistory: 'За этот день нет данных.',
    accuracyAndBattery: (meters, battery) => `±${meters} м · Заряд ${battery}%`,
    resetPassword: 'Сбросить пароль',
    resetPasswordTitle: 'Сбросить пароль?',
    resetPasswordMessage: name =>
      `${name} получит одноразовый код, чтобы задать новый пароль через «Забыли пароль?» на экране входа. До этого текущий пароль продолжает работать; новый пароль завершит вход на всех устройствах.`,
    createCode: 'Создать код',
    resetCodeTitle: 'Код сброса пароля',
    resetCodeMessage: (code, until) =>
      `${code}\n\nПередайте его. Код действует до ${until}.`,
    shareCode: 'Поделиться',
    resetCodeShareText: code =>
      `Ваш код сброса пароля FamilyNest: ${code}\nНа экране входа нажмите «Забыли пароль?» и введите email, этот код и новый пароль. Код действует 1 час.`,
    tooManyCodes:
      'Сегодня для этого участника создано максимальное число кодов. Попробуйте завтра.',
  },
  places: {
    add: 'Добавить',
    empty:
      'Добавьте места, например дом или школу, чтобы получать оповещения, когда члены семьи приходят или уходят.',
    addPlace: 'Добавить место',
    radius: meters => `Радиус ${meters} м`,
  },
  placeEditor: {
    hintMovePin: 'Перетаскивайте карту. Нажмите, чтобы переместить метку.',
    hintPlacePin: 'Перетаскивайте карту. Нажмите, чтобы поставить метку.',
    pinLabel: 'Расположение места',
    name: 'Название',
    radius: 'Радиус (метры)',
    meters: meters => `${meters} м`,
    save: 'Сохранить место',
    delete: 'Удалить место',
    deleteTitle: 'Удалить место?',
    deleteMessage: name =>
      name
        ? `Оповещения для «${name}» прекратятся.`
        : 'Оповещения для этого места прекратятся.',
    deleteConfirm: 'Удалить',
    nameInvalid: 'Название должно содержать от 1 до 100 символов.',
    radiusInvalid: max =>
      `Радиус должен быть положительным числом метров, не больше ${max}.`,
    locationMissing: 'Нажмите на карту, чтобы выбрать расположение места.',
  },
  settings: {
    location: 'Местоположение',
    shareLocation: 'Передавать моё местоположение',
    sharingOn: family =>
      family
        ? `Семья «${family}» видит, где вы находитесь.`
        : 'Ваша семья видит, где вы находитесь.',
    sharingOff: 'Семья видит, что вы приостановили передачу.',
    notifications: 'Уведомления',
    familyAlerts: 'Семейные оповещения',
    familyAlertsDescription:
      'Приход в места и уход из них, низкий заряд и сигналы SOS.',
    allowNotifications:
      'Разрешите уведомления для FamilyNest в настройках устройства.',
    family: 'Семья',
    invite: 'Пригласить члена семьи',
    inviteMessage: (family, token) =>
      `Присоединяйтесь к семье «${family}» в FamilyNest по этому коду приглашения (действует 72 часа):\n\n${token}`,
    language: 'Язык',
    server: 'Сервер',
    changeServerTitle: 'Сменить сервер?',
    changeServerMessage: url =>
      `Вы выйдете из аккаунта и подключитесь к ${url}.`,
    changeServerConfirm: 'Сменить',
    account: 'Аккаунт',
    changePassword: 'Сменить пароль',
    currentPassword: 'Текущий пароль',
    newPassword: 'Новый пароль',
    confirmPassword: 'Повторите новый пароль',
    saveNewPassword: 'Сохранить новый пароль',
    wrongCurrentPassword:
      'Текущий пароль неверный, или аккаунт временно заблокирован.',
    passwordChanged: 'Пароль изменён. На других устройствах выполнен выход.',
    signOut: 'Выйти',
    signOutTitle: 'Выйти?',
    signOutMessage: 'Передача местоположения на этом устройстве прекратится.',
  },
  server: {
    label: 'Сервер',
    change: 'Изменить',
    url: 'Адрес сервера',
    save: 'Сохранить сервер',
    invalid: 'Введите адрес, начинающийся с http:// или https://',
  },
  permissions: {
    backgroundTitle: 'Разрешить FamilyNest всегда получать местоположение?',
    backgroundMessage:
      'FamilyNest передаёт ваше местоположение семье, даже когда приложение закрыто, чтобы родные видели, где вы, и получали оповещения о местах. На следующем экране выберите «Разрешить в любом режиме».',
    notNow: 'Не сейчас',
    continue: 'Продолжить',
  },
  alerts: {
    sosTitle: 'Сигнал SOS',
    sosMessage: name => `${name}: нужна помощь!`,
  },
  notifications: {
    channelName: 'Семейные оповещения',
    channelDescription:
      'Приход в места и уход из них, низкий заряд и сигналы SOS',
    fallbackMessage: 'Новости семьи',
    trackingTitle: 'FamilyNest',
    trackingText: 'Ваше местоположение передаётся семье',
  },
};
