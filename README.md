# PlugGo 

Уеб приложение за търсене и резервиране на зарядни станции за електрически превозни средства

---

#  Описание

PlugGo е уеб базирана система, разработена с ASP.NET Core MVC, която позволява на потребителите да намират, разглеждат и резервират зарядни станции за електрически автомобили.

Приложението включва:

* Интерактивна карта (Google Maps)
* AI асистент за въпроси, свързани с електромобили
* Форум система
* Администраторски панел
* Управление на потребители и станции

---

 Изисквания

Преди стартиране се уверете, че имате:

* Visual Studio 2022
* .NET SDK (версията на проекта)
* SQL Server

---

  Стартиране на проекта

 1. Клониране на проекта

git clone https://github.com/TheWolfBG/PlugGo

 2. Отваряне

* Стартирайте Visual Studio 2022
* Отворете PlugGo.sln

3. Настройка на базата данни

В appsettings.json:

"ConnectionStrings": {
"DefaultConnection": "Server=YOUR_SERVER;Database=PlugGoDb;Trusted_Connection=True;MultipleActiveResultSets=true"
}

4. Миграции

В Package Manager Console:

Update-Database

 5. API ключове (User Secrets)

Проектът използва User Secrets.

Добавете:

{
"GoogleMaps:ApiKey": "YOUR_GOOGLE_MAPS_API_KEY",
"OpenAI:ApiKey": "YOUR_OPENAI_API_KEY",
"OpenAI:Model": "gpt-4.1-mini"
}

Забележка:
API ключовете НЕ се съхраняват в appsettings.json.

6. Стартиране

* Ctrl + F5
  или
* Start бутон във Visual Studio

---

Потребители

* Създайте нов акаунт
* Или добавете администратор в базата

---

AI Асистент

* Knowledge Base
* OpenAI интеграция
* EV въпроси

---

Основни функционалности

* Търсене на станции
* Карта
* Конектори (Type 2, CCS, CHAdeMO)
* Резервации
* Форум
* Админ панел

---

Технологии

* ASP.NET Core MVC
* Entity Framework Core
* SQL Server
* Google Maps API
* OpenAI API

---

Структура

/Controllers
/Models
/Data
/Views
/Services
/wwwroot

---

Чести проблеми

* DB не тръгва → connection string
* AI не работи → User Secrets
* Map не зарежда → API key

---

Бъдещо развитие

* По-добър AI
* Mobile app
* Плащания
* Натовареност

---

Автор

Теодор Трифонов 

